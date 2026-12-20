//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace NosCore.Dao
{
    internal interface IDaoQueryProvider : IAsyncQueryProvider
    {
        IEnumerable<T> Enumerate<T>(Expression expression);

        IAsyncEnumerator<T> EnumerateAsync<T>(Expression expression, CancellationToken cancellationToken);
    }

    internal sealed class DaoQueryable<T> : IOrderedQueryable<T>, IAsyncEnumerable<T>
    {
        private readonly IDaoQueryProvider _provider;

        public DaoQueryable(IDaoQueryProvider provider, Expression? expression = null)
        {
            _provider = provider;
            Expression = expression ?? Expression.Constant(this);
        }

        public Type ElementType => typeof(T);

        public Expression Expression { get; }

        public IQueryProvider Provider => _provider;

        public IEnumerator<T> GetEnumerator() => _provider.Enumerate<T>(Expression).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            _provider.EnumerateAsync<T>(Expression, cancellationToken);
    }

    // Runs a query written against the DTO on the entity set: every TDto in the expression becomes
    // TEntity, members are matched by name, and rows that come back as entities are mapped to DTOs
    // once the scope's context has been released.
    internal sealed class DaoQueryProvider<TEntity, TDto> : IDaoQueryProvider
        where TEntity : class
    {
        private static readonly MethodInfo ScalarAsyncMethod = typeof(DaoQueryProvider<TEntity, TDto>)
            .GetMethod(nameof(ScalarAsync), BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(nameof(ScalarAsync));

        private readonly Func<DbContext> _dbContextBuilder;
        private readonly Func<TEntity, TDto> _toDto;

        public DaoQueryProvider(Func<DbContext> dbContextBuilder, Func<TEntity, TDto> toDto)
        {
            _dbContextBuilder = dbContextBuilder;
            _toDto = toDto;
            Root = new DaoQueryable<TDto>(this);
        }

        public DaoQueryable<TDto> Root { get; }

        public IQueryable CreateQuery(Expression expression)
        {
            var element = expression.Type.GetInterfaces().Append(expression.Type)
                .First(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IQueryable<>))
                .GetGenericArguments()[0];
            return (IQueryable)(Activator.CreateInstance(typeof(DaoQueryable<>).MakeGenericType(element), this, expression)
                ?? throw new InvalidOperationException());
        }

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new DaoQueryable<TElement>(this, expression);

        public object Execute(Expression expression) => throw SyncQuery();

        public TResult Execute<TResult>(Expression expression) => throw SyncQuery();

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var result = typeof(TResult).GetGenericArguments().Single();
            return (TResult)(ScalarAsyncMethod.MakeGenericMethod(result).Invoke(this, [expression, cancellationToken])
                ?? throw new InvalidOperationException());
        }

        public IEnumerable<T> Enumerate<T>(Expression expression) => throw SyncQuery();

        public async IAsyncEnumerator<T> EnumerateAsync<T>(Expression expression, CancellationToken cancellationToken)
        {
            var rows = await ListAsync<T>(expression, cancellationToken);
            foreach (var row in rows)
            {
                yield return row;
            }
        }

        private async Task<List<T>> ListAsync<T>(Expression expression, CancellationToken cancellationToken)
        {
            if (typeof(T) == typeof(TDto))
            {
                List<TEntity> entities;
                using (var lease = await AmbientDbContext.LeaseAsync(_dbContextBuilder))
                {
                    entities = await EntityProvider(lease.Context).CreateQuery<TEntity>(Translate(expression, lease.Context))
                        .ToListAsync(cancellationToken);
                }

                return (List<T>)(object)entities.ConvertAll(e => _toDto(e));
            }

            using (var lease = await AmbientDbContext.LeaseAsync(_dbContextBuilder))
            {
                return await EntityProvider(lease.Context).CreateQuery<T>(Translate(expression, lease.Context))
                    .ToListAsync(cancellationToken);
            }
        }

        private async Task<T?> ScalarAsync<T>(Expression expression, CancellationToken cancellationToken)
        {
            if (typeof(T) == typeof(TDto))
            {
                TEntity? entity;
                using (var lease = await AmbientDbContext.LeaseAsync(_dbContextBuilder))
                {
                    entity = await EntityProvider(lease.Context)
                        .ExecuteAsync<Task<TEntity?>>(Translate(expression, lease.Context), cancellationToken);
                }

                return entity == null ? default : (T?)(object?)_toDto(entity);
            }

            using (var lease = await AmbientDbContext.LeaseAsync(_dbContextBuilder))
            {
                return await EntityProvider(lease.Context)
                    .ExecuteAsync<Task<T>>(Translate(expression, lease.Context), cancellationToken);
            }
        }

        private static NotSupportedException SyncQuery() =>
            new("A DAO query only runs asynchronously: use ToListAsync, FirstOrDefaultAsync, CountAsync and the other async operators.");

        private static IAsyncQueryProvider EntityProvider(DbContext context) =>
            (IAsyncQueryProvider)context.Set<TEntity>().AsQueryable().Provider;

        private Expression Translate(Expression expression, DbContext context) =>
            new DtoToEntityVisitor(Root, context.Set<TEntity>().AsQueryable().Expression).Visit(expression);

        private sealed class DtoToEntityVisitor(DaoQueryable<TDto> root, Expression entityRoot) : ExpressionVisitor
        {
            private readonly Dictionary<ParameterExpression, ParameterExpression> _parameters = new();

            protected override Expression VisitConstant(ConstantExpression node) =>
                ReferenceEquals(node.Value, root) ? entityRoot : node;

            protected override Expression VisitParameter(ParameterExpression node) =>
                _parameters.TryGetValue(node, out var replaced) ? replaced : node;

            protected override Expression VisitLambda<T>(Expression<T> node)
            {
                var parameters = node.Parameters.Select(p =>
                {
                    var type = Substitute(p.Type);
                    if (type == p.Type)
                    {
                        return p;
                    }

                    var replaced = Expression.Parameter(type, p.Name);
                    _parameters[p] = replaced;
                    return replaced;
                }).ToList();
                return Expression.Lambda(Visit(node.Body), parameters);
            }

            protected override Expression VisitMember(MemberExpression node)
            {
                var target = Visit(node.Expression);
                if (target != null && target.Type != node.Expression?.Type)
                {
                    return Expression.PropertyOrField(target, node.Member.Name);
                }

                return node.Update(target);
            }

            protected override Expression VisitUnary(UnaryExpression node)
            {
                var operand = Visit(node.Operand);
                return node.NodeType is ExpressionType.Convert or ExpressionType.TypeAs
                    ? Expression.MakeUnary(node.NodeType, operand, Substitute(node.Type))
                    : node.Update(operand);
            }

            protected override Expression VisitTypeBinary(TypeBinaryExpression node) =>
                Expression.TypeIs(Visit(node.Expression), Substitute(node.TypeOperand));

            protected override Expression VisitMethodCall(MethodCallExpression node)
            {
                var target = Visit(node.Object);
                var arguments = Visit(node.Arguments);
                var method = node.Method;
                if (method.IsGenericMethod)
                {
                    var generics = method.GetGenericArguments();
                    var substituted = generics.Select(Substitute).ToArray();
                    if (!generics.SequenceEqual(substituted))
                    {
                        method = method.GetGenericMethodDefinition().MakeGenericMethod(substituted);
                    }
                }

                return Expression.Call(target, method, arguments);
            }

            private static Type Substitute(Type type)
            {
                if (type == typeof(TDto))
                {
                    return typeof(TEntity);
                }

                if (!type.IsGenericType)
                {
                    return type;
                }

                var arguments = type.GetGenericArguments();
                var substituted = arguments.Select(Substitute).ToArray();
                return arguments.SequenceEqual(substituted) ? type : type.GetGenericTypeDefinition().MakeGenericType(substituted);
            }
        }
    }
}
