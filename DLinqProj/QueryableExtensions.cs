using System.Linq;
using System.Linq.Expressions;
using System.Collections.Generic;
using System;

namespace DLinq
{
    public static class SqlQueryExtensions
    {
        public static (string sql, object parameters) ToSql(this SqlQuery queryable, QueryOptions? options = null)
        {
            if (queryable.Provider is QueryProvider provider)
            {
                var sql = provider.Translator.Translate(queryable.selectNode, out var parameters, options);
                var dict = new Dictionary<string, object>();
                for (int i = 0; i < parameters.Count; i++)
                {
                    dict[$"p{i}"] = parameters[i];
                }
                var anonParams = QueryTranslator.ToAnonymousObject(dict);
                return (sql, anonParams);
            }
            throw new NotSupportedException("ToSql is only supported for SqlQuery using QueryProvider.");
        }

        public static object ToAnonymousObject(Dictionary<string, object> dict)
        {
            // Use QueryTranslator's implementation
            return QueryTranslator.ToAnonymousObject(dict);
        }

        public static SqlQuery<T> ToSqlQuery<T>(this SqlQuery<T> source)
        {
            return (SqlQuery<T>)source;
        }

        /// <summary>
        /// Adds a keyset seek predicate to the query and returns the same query for chaining.
        /// The query's ordering defines the cursor properties and sort directions.
        /// </summary>
        public static SqlQuery<T> AddSeekPredicate<T, TCursor>(this SqlQuery<T> query, TCursor cursor, bool forward = true)
        {
            new KeysetPagination().ApplyToQuery(query, cursor, forward);
            return query;
        }

        /// <summary>
        /// Reverses the query's sort directions and returns the same query for chaining.
        /// For backward keyset paging, apply the seek predicate first and reverse the returned rows
        /// to restore their original order.
        /// </summary>
        public static SqlQuery<T> ReverseSorting<T>(this SqlQuery<T> query)
        {
            new KeysetPagination().ReverseSorting(query);
            return query;
        }
    }
}