//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;

namespace NosCore.Dao.Extensions
{
    /// <summary>
    /// Extension methods for DbSet to support finding entities by multiple keys.
    /// </summary>
    public static class DbContextFindAllExtensions
    {
        /// <summary>
        /// Converts an enumerable of values into a tuple.
        /// </summary>
        /// <typeparam name="T">The type of values</typeparam>
        /// <param name="values">The values to convert</param>
        /// <returns>A tuple containing all the values</returns>
        public static ITuple GetTuple<T>(this IEnumerable<T> values)
        {
            var enumerable = values.ToArray();
            var genericType = Type.GetType("System.Tuple`" + enumerable.Length) ?? throw new InvalidOperationException();
            var typeArgs = enumerable.Select(_ => typeof(T)).ToArray();
            var specificType = genericType.MakeGenericType(typeArgs);
            var constructorArguments = enumerable.Cast<object>().ToArray();
            return (ITuple)(Activator.CreateInstance(specificType, constructorArguments) ?? throw new InvalidOperationException());
        }

        /// <summary>
        /// Finds all entities matching any of the provided key values.
        /// </summary>
        /// <typeparam name="T">The entity type</typeparam>
        /// <typeparam name="TKey">The key type</typeparam>
        /// <param name="dbSet">The database set</param>
        /// <param name="keyProperty">The key properties</param>
        /// <param name="keyValues">The key values to search for</param>
        /// <returns>A queryable of matching entities</returns>
        public static IQueryable<T> FindAll<T, TKey>(this DbSet<T> dbSet, PropertyInfo[] keyProperty,
            params TKey[] keyValues)
        where T : class
        {
            var list = keyValues.ToList();
            return keyProperty.Length == 1 ? dbSet.FindAll(keyProperty, list) : dbSet.FindAllComposite(keyProperty, list);
        }

        // Read the way a lambda reads a captured variable, so the values are sent as parameters. As constants
        // they would be part of the query, which is then translated and compiled again for every new key.
        private static Expression AsParameter(object? value, Type type)
        {
            var captured = Activator.CreateInstance(typeof(StrongBox<>).MakeGenericType(type), [value]) ?? throw new InvalidOperationException();
            return Expression.Field(Expression.Constant(captured), nameof(StrongBox<object>.Value));
        }

        private static IQueryable<T> FindAll<T, TKey>(this DbSet<T> dbSet, PropertyInfo[] keyProperty, List<TKey> list)
            where T : class
        {
            var parameter = Expression.Parameter(typeof(T), "e");
            var methodInfo = typeof(List<TKey>).GetMethod("Contains") ?? throw new InvalidOperationException();
            var body = Expression.Call(AsParameter(list, typeof(List<TKey>)), methodInfo,
                Expression.MakeMemberAccess(parameter, keyProperty.First()));
            var predicateExpression = Expression.Lambda<Func<T, bool>>(body, parameter);
            return dbSet.Where(predicateExpression);
        }

        private static IQueryable<T> FindAllComposite<T, TKey>(this DbSet<T> dbSet, PropertyInfo[] keyProperty, List<TKey> list)
            where T : class
        {
            Expression WriteKeyQuery(object? key, Expression entity)
            {
                var values = key is IEnumerable<object> enumerable
                    ? enumerable
                    : (key ?? throw new InvalidOperationException()).GetType().GetFields().OrderBy(field => field.MetadataToken)
                        .Select(field => field.GetValue(key));
                return values
                    .Select((value, i) => (Expression)Expression.Equal(AsParameter(value, keyProperty[i].PropertyType), Expression.Property(entity, keyProperty[i].Name)))
                    .Aggregate((left, right) => Expression.AndAlso(left, right));
            }

            if (list.Count == 0)
            {
                return dbSet.Where(_ => false);
            }

            var parameter = Expression.Parameter(typeof(T), "e");
            var lambda = Expression.Lambda<Func<T, bool>>(
                list.Select(s => WriteKeyQuery(s, parameter)).Aggregate((left, right) => Expression.OrElse(left, right)), parameter);
            return dbSet.Where(lambda);
        }
    }
}
