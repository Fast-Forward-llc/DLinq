using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace DLinq
{
    public class KeysetPagination
    {
        /// <summary>
        /// Reverses the direction of every OrderBy expression on the query's select node.
        /// Used to fetch the page immediately before a cursor: rows are queried in reverse
        /// sort order (so "before" rows closest to the cursor are returned via a Take), and
        /// the caller is expected to re-reverse the resulting page back to the original order.
        /// </summary>
        public SqlQuery ReverseSorting(SqlQuery query)
        {
            if (query == null) return query;

            var orderByExpr = query.selectNode.OrderByExpr;
            for (var i = 0; i < orderByExpr.Count; i++)
            {
                var (expression, descending) = orderByExpr[i];
                orderByExpr[i] = (expression, !descending);
            }

            return query;
        }

        /// <summary>
        /// Adds the lexicographic (row-value) `WHERE` predicate needed to perform keyset
        /// (a.k.a. "seek") pagination of <paramref name="query"/>, based on the query's own
        /// <see cref="SqlSelectNode.OrderByExpr"/> list and the last-seen row's <paramref name="cursor"/>
        /// values for those same columns.
        /// </summary>
        /// <remarks>
        /// For an OrderBy of (A asc, B desc, C asc) the standard lexicographic/tuple comparison
        /// predicate to find rows strictly "after" a cursor (a0,b0,c0) is:
        /// <code>
        /// (A > a0)
        /// OR (A = a0 AND B &lt; b0)
        /// OR (A = a0 AND B = b0 AND C > c0)
        /// </code>
        /// i.e. for each OrderBy column, in order, all prior columns must be equal to the cursor's
        /// values and the current column must satisfy the seek direction's comparison operator;
        /// these per-column clauses are OR'd together.
        /// Each <see cref="SqlSelectNode.OrderByExpr"/> entry is expected to project a single
        /// simple member (e.g. <c>x => x.Path</c>) — the same shape enforced by DLinq's own
        /// OrderBy/ThenBy (<c>AddOrderBy</c> only accepts simple <see cref="MemberExpression"/>s).
        /// </remarks>
        /// <param name="query">The query whose OrderByExpr defines the keyset sort columns.</param>
        /// <param name="cursor">
        /// The last-seen row (the cursor position). Must supply a value for every property
        /// referenced by <paramref name="query"/>'s OrderByExpr list.
        /// </param>
        /// <param name="forward">
        /// True to seek rows that come "after" the cursor (i.e. the next page in the query's
        /// current sort order); false to seek rows that come "before" it (used together with
        /// <see cref="ReverseSorting"/> when paging backwards).
        /// </param>
        public SqlQuery ApplyToQuery<TCursor>(SqlQuery query, TCursor cursor, bool forward = true)
        {
            if (query == null) return query;
            var orderByExpr = query.selectNode.OrderByExpr;
            if (orderByExpr == null || orderByExpr.Count == 0 || cursor == null) return query;

            // All comparisons are rebuilt against a single shared parameter (the first OrderByExpr
            // entry's parameter) since each OrderByExpr entry may have been built independently
            // (e.g. dynamic sortBy columns resolved via DLinq's OrderBy(IEnumerable<OrderBy>) each
            // get their own "x" parameter) and the final predicate must be a single lambda with
            // one parameter.
            var sharedParameter = orderByExpr[0].Expression.Parameters[0];

            // Build: OR across i in [0..N), of: (col_0 == cursor_0 AND ... AND col_(i-1) == cursor_(i-1) AND col_i <op> cursor_i)
            Expression? keysetPredicate = null;
            for (var i = 0; i < orderByExpr.Count; i++)
            {
                var (expression, descending) = orderByExpr[i];
                var member = GetSimpleMemberExpression(expression.Body)
                    ?? throw new NotSupportedException("Keyset pagination only supports simple member OrderBy/ThenBy expressions.");

                var parameter = sharedParameter;

                Expression? clause = null;
                for (var j = 0; j <= i; j++)
                {
                    var (priorExpression, priorDescending) = orderByExpr[j];
                    var priorMember = GetSimpleMemberExpression(priorExpression.Body)!;
                    // Re-bind the prior member expression onto the shared parameter so all
                    // comparisons in this AND-chain — and the final combined lambda — reference
                    // the same lambda parameter, regardless of which OrderByExpr entry it came from.
                    var boundMember = ReplaceParameter(priorMember, priorExpression.Parameters[0], parameter);
                    var cursorValue = Expression.Constant(GetPropertyValue(cursor, priorMember.Member.Name), boundMember.Type);

                    Expression comparison;
                    if (j < i)
                    {
                        comparison = Expression.Equal(boundMember, cursorValue);
                    }
                    else
                    {
                        var priorUseGreaterThan = priorDescending != forward;
                        comparison = BuildComparison(boundMember, cursorValue, priorUseGreaterThan);
                    }

                    clause = clause == null ? comparison : Expression.AndAlso(clause, comparison);
                }

                keysetPredicate = keysetPredicate == null ? clause : Expression.OrElse(keysetPredicate, clause!);
            }

            if (keysetPredicate == null) return query;

            var lambda = Expression.Lambda(keysetPredicate, sharedParameter);
            query.selectNode.ChainedWherePredicates.Add((lambda, "AND"));
            return query;
        }

        private static readonly MethodInfo StringGreaterThanMethod =
            typeof(KeysetPagination).GetMethod(nameof(StringGreaterThan), BindingFlags.NonPublic | BindingFlags.Static)!;
        private static readonly MethodInfo StringLessThanMethod =
            typeof(KeysetPagination).GetMethod(nameof(StringLessThan), BindingFlags.NonPublic | BindingFlags.Static)!;

        // These bodies are never actually invoked: DLinq's expression translator only inspects
        // BinaryExpression.NodeType (mapped to SQL ">"/"<") and never compiles/executes the
        // supplied MethodInfo. They exist solely so Expression.GreaterThan/LessThan can build a
        // valid node for operand types (e.g. string, enums) that don't define the operator
        // overloads that Expression.GreaterThan/LessThan require by default.
        private static bool StringGreaterThan(string a, string b) => string.CompareOrdinal(a, b) > 0;
        private static bool StringLessThan(string a, string b) => string.CompareOrdinal(a, b) < 0;

        /// <summary>
        /// Builds a "greater than" or "less than" comparison between <paramref name="member"/> and
        /// <paramref name="value"/>. <see cref="Expression.GreaterThan(Expression, Expression)"/> and
        /// <see cref="Expression.LessThan(Expression, Expression)"/> require the operand type to
        /// either be numeric/comparable or define the appropriate operator overloads, which types
        /// like <see cref="string"/> and enums don't. For those cases we either supply an explicit
        /// comparison method (string) or convert the operands to their underlying comparable type
        /// (enums), since DLinq's translator only reads the resulting NodeType to emit SQL
        /// "&gt;"/"&lt;" and doesn't invoke the comparison itself.
        /// </summary>
        protected static Expression BuildComparison(Expression member, Expression value, bool greaterThan)
        {
            if (member.Type == typeof(string))
            {
                return greaterThan
                    ? Expression.GreaterThan(member, value, liftToNull: false, StringGreaterThanMethod)
                    : Expression.LessThan(member, value, liftToNull: false, StringLessThanMethod);
            }

            var memberType = member.Type;
            var underlyingType = Nullable.GetUnderlyingType(memberType) ?? memberType;

            // Some "enum-like" properties (e.g. FsNodeTypeCode) are actually wrapper classes with
            // an implicit conversion operator to a real backing enum, rather than an enum type
            // themselves. Detect that shape and convert through the backing enum first.
            if (!underlyingType.IsEnum)
            {
                var enumConversionOperator = underlyingType
                    .GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "op_Implicit" && m.ReturnType.IsEnum && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == underlyingType);
                if (enumConversionOperator != null)
                {
                    member = Expression.Convert(member, enumConversionOperator.ReturnType, enumConversionOperator);
                    value = Expression.Convert(value, enumConversionOperator.ReturnType, enumConversionOperator);
                    underlyingType = enumConversionOperator.ReturnType;
                }
            }

            if (underlyingType.IsEnum)
            {
                var enumUnderlyingType = Enum.GetUnderlyingType(underlyingType);
                var convertedMember = Expression.Convert(member, enumUnderlyingType);
                var convertedValue = Expression.Convert(value, enumUnderlyingType);
                return greaterThan
                    ? Expression.GreaterThan(convertedMember, convertedValue)
                    : Expression.LessThan(convertedMember, convertedValue);
            }

            return greaterThan
                ? Expression.GreaterThan(member, value)
                : Expression.LessThan(member, value);
        }

        /// <summary>
        /// Unwraps a Convert/ConvertChecked unary node (as produced by OrderBy expressions whose
        /// body is boxed to <c>object</c>) to find the underlying simple <see cref="MemberExpression"/>.
        /// </summary>
        private static MemberExpression? GetSimpleMemberExpression(Expression body)
        {
            if (body is UnaryExpression unary && (unary.NodeType == ExpressionType.Convert || unary.NodeType == ExpressionType.ConvertChecked))
                body = unary.Operand;
            return body as MemberExpression;
        }

        /// <summary>
        /// Rebuilds a member-access expression against a different root parameter, so a
        /// <see cref="MemberExpression"/> captured from one lambda (e.g. <c>ThenBy</c>'s own
        /// parameter) can be reused inside another lambda's body.
        /// </summary>
        private static MemberExpression ReplaceParameter(MemberExpression member, ParameterExpression from, ParameterExpression to)
        {
            if (member.Expression == from) return Expression.PropertyOrField(to, member.Member.Name);
            throw new NotSupportedException("Keyset pagination only supports single-level member access (e.g. x => x.Property).");
        }

        /// <summary>
        /// Reads the cursor's value for the given property name via reflection.
        /// </summary>
        private static object? GetPropertyValue<TCursor>(TCursor cursor, string propertyName)
        {
            var prop = typeof(TCursor).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public)
                ?? throw new ArgumentException($"Cursor type '{typeof(TCursor).Name}' does not have a property named '{propertyName}'.", nameof(cursor));
            return prop.GetValue(cursor);
        }
    }
}
