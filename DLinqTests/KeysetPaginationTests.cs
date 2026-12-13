using System.Linq.Expressions;
using DLinq;

namespace DLinqTests
{
    [TestClass]
    public class KeysetPaginationTests
    {
        private readonly KeysetPagination pagination = new();

        private enum Rank : short
        {
            Low = 1,
            Medium = 2,
            High = 3
        }

        private sealed class RankWrapper
        {
            public RankWrapper(Rank value) => Value = value;
            public Rank Value { get; }
            public static implicit operator Rank(RankWrapper value) => value.Value;
        }

        private sealed class Row
        {
            public int Id { get; set; }
            public int Age { get; set; }
            public string Name { get; set; } = string.Empty;
            public Rank Rank { get; set; }
            public RankWrapper WrappedRank { get; set; } = new(Rank.Low);
            public Row? Parent { get; set; }
        }

        private sealed class ExposedKeysetPagination : KeysetPagination
        {
            public static Expression Compare(Expression member, Expression value, bool greaterThan) =>
                BuildComparison(member, value, greaterThan);
        }

        private static SqlQuery<Row> NewQuery() => new(new QueryProvider(new SqlServerDialect()));

        private static Func<Row, bool> GetPredicate(SqlQuery<Row> query)
        {
            Assert.HasCount(1, query.selectNode.ChainedWherePredicates);
            var (predicate, logicalOperator) = query.selectNode.ChainedWherePredicates[0];
            Assert.AreEqual("AND", logicalOperator);
            return ((Expression<Func<Row, bool>>)predicate).Compile();
        }

        [TestMethod]
        public void ReverseSorting_NullQuery_ReturnsNull()
        {
            Assert.IsNull(pagination.ReverseSorting(null!));
        }

        [TestMethod]
        public void ReverseSorting_ReversesEveryDirectionInPlace_AndIsReversible()
        {
            var query = NewQuery().OrderBy(x => x.Age).ThenByDescending(x => x.Id);
            var firstExpression = query.selectNode.OrderByExpr[0].Expression;
            var secondExpression = query.selectNode.OrderByExpr[1].Expression;

            Assert.AreSame(query, pagination.ReverseSorting(query));
            Assert.AreSame(firstExpression, query.selectNode.OrderByExpr[0].Expression);
            Assert.AreSame(secondExpression, query.selectNode.OrderByExpr[1].Expression);
            Assert.IsTrue(query.selectNode.OrderByExpr[0].Descending);
            Assert.IsFalse(query.selectNode.OrderByExpr[1].Descending);

            Assert.AreSame(query, pagination.ReverseSorting(query));
            Assert.IsFalse(query.selectNode.OrderByExpr[0].Descending);
            Assert.IsTrue(query.selectNode.OrderByExpr[1].Descending);
        }

        [TestMethod]
        public void ReverseSorting_NoOrderBy_ReturnsSameQuery()
        {
            var query = NewQuery();
            Assert.AreSame(query, pagination.ReverseSorting(query));
            Assert.IsEmpty(query.selectNode.OrderByExpr);
        }

        [TestMethod]
        public void ReverseSortingExtension_ReversesDirectionsAndPreservesTypedQuery()
        {
            var query = NewQuery().OrderBy(x => x.Age).ThenByDescending(x => x.Id);

            SqlQuery<Row> result = query.ReverseSorting().Take(5);

            Assert.AreSame(query, result);
            Assert.AreEqual(5, result.selectNode.Take);
            Assert.IsTrue(result.selectNode.OrderByExpr[0].Descending);
            Assert.IsFalse(result.selectNode.OrderByExpr[1].Descending);
            Assert.AreSame(query, query.ReverseSorting());
            Assert.IsFalse(result.selectNode.OrderByExpr[0].Descending);
            Assert.IsTrue(result.selectNode.OrderByExpr[1].Descending);
        }

        [TestMethod]
        public void ReverseSortingExtension_NoOrderBy_ReturnsSameQuery()
        {
            var query = NewQuery();

            Assert.AreSame(query, query.ReverseSorting());
            Assert.IsEmpty(query.selectNode.OrderByExpr);
        }

        [TestMethod]
        public void ApplyToQuery_NullQuery_ReturnsNull()
        {
            Assert.IsNull(pagination.ApplyToQuery<Row>(null!, new Row()));
        }

        [TestMethod]
        public void ApplyToQuery_NoOrderByOrNullCursor_DoesNotAddPredicate()
        {
            var unordered = NewQuery();
            var ordered = NewQuery().OrderBy(x => x.Id);
            Assert.AreSame(unordered, pagination.ApplyToQuery(unordered, new Row()));
            Assert.AreSame(ordered, pagination.ApplyToQuery<Row?>(ordered, null));
            Assert.IsEmpty(unordered.selectNode.ChainedWherePredicates);
            Assert.IsEmpty(ordered.selectNode.ChainedWherePredicates);
        }

        [TestMethod]
        [DataRow(false, true, true)]
        [DataRow(false, false, false)]
        [DataRow(true, true, false)]
        [DataRow(true, false, true)]
        public void ApplyToQuery_SingleColumn_UsesSortAndSeekDirections(bool descending, bool forward, bool greaterThan)
        {
            var query = NewQuery();
            if (descending)
                query.OrderByDescending(x => x.Id);
            else
                query.OrderBy(x => x.Id);

            Assert.AreSame(query, pagination.ApplyToQuery(query, new { Id = 10 }, forward));
            var predicate = GetPredicate(query);
            Assert.AreEqual(greaterThan, predicate(new Row { Id = 11 }));
            Assert.AreEqual(!greaterThan, predicate(new Row { Id = 9 }));
            Assert.IsFalse(predicate(new Row { Id = 10 }));
        }

        [TestMethod]
        public void AddSeekPredicate_DefaultForward_ReturnsSameTypedQueryForChaining()
        {
            var query = NewQuery().OrderBy(x => x.Id);

            SqlQuery<Row> result = query.AddSeekPredicate(new { Id = 10 }).Take(5);

            Assert.AreSame(query, result);
            Assert.AreEqual(5, result.selectNode.Take);
            var predicate = GetPredicate(result);
            Assert.IsTrue(predicate(new Row { Id = 11 }));
            Assert.IsFalse(predicate(new Row { Id = 10 }));
            Assert.IsFalse(predicate(new Row { Id = 9 }));
        }

        [TestMethod]
        public void AddSeekPredicate_Backward_ForwardsCursorAndDirection()
        {
            var query = NewQuery().OrderBy(x => x.Id);

            Assert.AreSame(query, query.AddSeekPredicate(new { Id = 10 }, forward: false));
            var predicate = GetPredicate(query);
            Assert.IsTrue(predicate(new Row { Id = 9 }));
            Assert.IsFalse(predicate(new Row { Id = 10 }));
            Assert.IsFalse(predicate(new Row { Id = 11 }));
        }

        [TestMethod]
        public void ReverseSortingExtension_BackwardKeyset_SeeksUsingOriginalOrder()
        {
            var query = NewQuery().OrderBy(x => x.Age).ThenByDescending(x => x.Id);

            var result = query.AddSeekPredicate(new { Age = 30, Id = 10 }, forward: false)
                .ReverseSorting()
                .Take(2);

            Assert.AreSame(query, result);
            var predicate = GetPredicate(result);
            Assert.IsTrue(predicate(new Row { Age = 29, Id = 1 }));
            Assert.IsTrue(predicate(new Row { Age = 30, Id = 11 }));
            Assert.IsFalse(predicate(new Row { Age = 30, Id = 9 }));
            Assert.IsFalse(predicate(new Row { Age = 30, Id = 10 }));
            Assert.IsFalse(predicate(new Row { Age = 31, Id = 1 }));
            Assert.IsTrue(result.selectNode.OrderByExpr[0].Descending);
            Assert.IsFalse(result.selectNode.OrderByExpr[1].Descending);
            Assert.AreEqual(2, result.selectNode.Take);
            var (sql, _) = result.ToSql();
            StringAssert.Contains(sql, "ORDER BY [t1].[Age] DESC, [t1].[Id] ASC");
        }

        [TestMethod]
        public void AddSeekPredicate_MissingCursorProperty_PropagatesError()
        {
            var query = NewQuery().OrderBy(x => x.Id);

            var exception = Assert.ThrowsExactly<ArgumentException>(() => query.AddSeekPredicate(new { Age = 10 }));
            Assert.AreEqual("cursor", exception.ParamName);
            Assert.IsEmpty(query.selectNode.ChainedWherePredicates);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void ApplyToQuery_MixedDirections_UsesLexicographicComparison(bool forward)
        {
            var query = NewQuery().OrderBy(x => x.Age).ThenByDescending(x => x.Id).ThenBy(x => x.Name);
            var cursor = new { Age = 30, Id = 10, Name = "M" };
            Assert.AreNotSame(query.selectNode.OrderByExpr[0].Expression.Parameters[0], query.selectNode.OrderByExpr[1].Expression.Parameters[0]);

            pagination.ApplyToQuery(query, cursor, forward);
            var predicate = GetPredicate(query);
            Assert.AreEqual(forward, predicate(new Row { Age = 31, Id = 100, Name = "A" }));
            Assert.AreEqual(!forward, predicate(new Row { Age = 29, Id = 0, Name = "Z" }));
            Assert.AreEqual(forward, predicate(new Row { Age = 30, Id = 9, Name = "A" }));
            Assert.AreEqual(!forward, predicate(new Row { Age = 30, Id = 11, Name = "Z" }));
            Assert.AreEqual(forward, predicate(new Row { Age = 30, Id = 10, Name = "Z" }));
            Assert.AreEqual(!forward, predicate(new Row { Age = 30, Id = 10, Name = "A" }));
            Assert.IsFalse(predicate(new Row { Age = 30, Id = 10, Name = "M" }));
        }

        [TestMethod]
        public void ApplyToQuery_MixedDirections_TranslatesSeekAndExistingFilterToSql()
        {
            var query = NewQuery().Where(x => x.Age > 18).OrderBy(x => x.Name).ThenByDescending(x => x.Id);
            pagination.ApplyToQuery(query, new { Name = "M", Id = 10 });

            var (sql, parameters) = query.ToSql();
            Assert.AreEqual("SELECT * FROM [Row] AS [t1]\r\nWHERE [t1].[Age] > @p0 AND ([t1].[Name] > @p1 OR ([t1].[Name] = @p2 AND [t1].[Id] < @p3)) ORDER BY [t1].[Name] ASC, [t1].[Id] DESC", sql);
            var values = (IDictionary<string, object>)parameters;
            Assert.HasCount(4, values);
            Assert.AreEqual(18, values["p0"]);
            Assert.AreEqual("M", values["p1"]);
            Assert.AreEqual("M", values["p2"]);
            Assert.AreEqual(10, values["p3"]);
        }

        [TestMethod]
        public void ApplyToQuery_PreservesExistingWherePredicate_AndAddsSeekWithAnd()
        {
            var query = NewQuery().Where(x => x.Age > 18).OrderBy(x => x.Id);
            var existing = query.selectNode.ChainedWherePredicates.ToArray();

            pagination.ApplyToQuery(query, new { Id = 5 });

            Assert.HasCount(existing.Length + 1, query.selectNode.ChainedWherePredicates);
            for (var i = 0; i < existing.Length; i++)
                Assert.AreEqual(existing[i], query.selectNode.ChainedWherePredicates[i]);
            var (seek, logicalOperator) = query.selectNode.ChainedWherePredicates[^1];
            Assert.AreEqual("AND", logicalOperator);
            var predicate = ((Expression<Func<Row, bool>>)seek).Compile();
            Assert.IsTrue(predicate(new Row { Id = 6 }));
            Assert.IsFalse(predicate(new Row { Id = 5 }));
        }

        [TestMethod]
        public void ApplyToQuery_BoxedMember_UnwrapsConversion()
        {
            var query = NewQuery();
            Expression<Func<Row, object>> order = row => row.Id;
            query.selectNode.OrderByExpr.Add((order, false));

            pagination.ApplyToQuery(query, new { Id = 5 });

            var predicate = GetPredicate(query);
            Assert.IsTrue(predicate(new Row { Id = 6 }));
            Assert.IsFalse(predicate(new Row { Id = 5 }));
        }

        [TestMethod]
        public void ApplyToQuery_UnsupportedOrderExpression_ThrowsWithoutAddingPredicate()
        {
            var query = NewQuery();
            Expression<Func<Row, int>> order = row => row.Id + 1;
            query.selectNode.OrderByExpr.Add((order, false));

            var exception = Assert.ThrowsExactly<NotSupportedException>(() => pagination.ApplyToQuery(query, new { Id = 5 }));
            StringAssert.Contains(exception.Message, "simple member");
            Assert.IsEmpty(query.selectNode.ChainedWherePredicates);
        }

        [TestMethod]
        public void ApplyToQuery_NestedMember_ThrowsWithoutAddingPredicate()
        {
            var query = NewQuery();
            Expression<Func<Row, int>> order = row => row.Parent!.Id;
            query.selectNode.OrderByExpr.Add((order, false));

            var exception = Assert.ThrowsExactly<NotSupportedException>(() => pagination.ApplyToQuery(query, new { Id = 5 }));
            StringAssert.Contains(exception.Message, "single-level member");
            Assert.IsEmpty(query.selectNode.ChainedWherePredicates);
        }

        [TestMethod]
        public void ApplyToQuery_CursorMissingProperty_ThrowsWithoutAddingPredicate()
        {
            var query = NewQuery().OrderBy(x => x.Id);
            var exception = Assert.ThrowsExactly<ArgumentException>(() => pagination.ApplyToQuery(query, new { Age = 5 }));
            Assert.AreEqual("cursor", exception.ParamName);
            StringAssert.Contains(exception.Message, "Id");
            Assert.IsEmpty(query.selectNode.ChainedWherePredicates);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void BuildComparison_NumericAndString_CompareInRequestedDirection(bool greaterThan)
        {
            var number = Expression.Parameter(typeof(int), "number");
            var numeric = ExposedKeysetPagination.Compare(number, Expression.Constant(10), greaterThan);
            Assert.AreEqual(greaterThan ? ExpressionType.GreaterThan : ExpressionType.LessThan, numeric.NodeType);
            var numericPredicate = Expression.Lambda<Func<int, bool>>(numeric, number).Compile();
            Assert.AreEqual(greaterThan, numericPredicate(11));
            Assert.AreEqual(!greaterThan, numericPredicate(9));
            Assert.IsFalse(numericPredicate(10));

            var text = Expression.Parameter(typeof(string), "text");
            var stringComparison = ExposedKeysetPagination.Compare(text, Expression.Constant("M"), greaterThan);
            Assert.AreEqual(greaterThan ? ExpressionType.GreaterThan : ExpressionType.LessThan, stringComparison.NodeType);
            var stringPredicate = Expression.Lambda<Func<string, bool>>(stringComparison, text).Compile();
            Assert.AreEqual(greaterThan, stringPredicate("Z"));
            Assert.AreEqual(!greaterThan, stringPredicate("A"));
            Assert.IsFalse(stringPredicate("M"));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void BuildComparison_NullableNumericAndEnum_CompareNonNullValues(bool greaterThan)
        {
            var number = Expression.Parameter(typeof(int?), "number");
            var numeric = ExposedKeysetPagination.Compare(number, Expression.Constant(10, typeof(int?)), greaterThan);
            var numericPredicate = Expression.Lambda<Func<int?, bool>>(numeric, number).Compile();
            Assert.AreEqual(greaterThan, numericPredicate(11));
            Assert.AreEqual(!greaterThan, numericPredicate(9));
            Assert.IsFalse(numericPredicate(10));
            Assert.IsFalse(numericPredicate(null));

            var rank = Expression.Parameter(typeof(Rank?), "rank");
            var comparison = ExposedKeysetPagination.Compare(rank, Expression.Constant(Rank.Medium, typeof(Rank?)), greaterThan);
            var predicate = Expression.Lambda<Func<Rank?, bool>>(comparison, rank).Compile();
            Assert.AreEqual(greaterThan, predicate(Rank.High));
            Assert.AreEqual(!greaterThan, predicate(Rank.Low));
            Assert.IsFalse(predicate(Rank.Medium));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void BuildComparison_EnumAndWrapper_CompareUnderlyingValues(bool greaterThan)
        {
            var rank = Expression.Parameter(typeof(Rank), "rank");
            var comparison = ExposedKeysetPagination.Compare(rank, Expression.Constant(Rank.Medium), greaterThan);
            var binary = (BinaryExpression)comparison;
            Assert.AreEqual(greaterThan ? ExpressionType.GreaterThan : ExpressionType.LessThan, binary.NodeType);
            Assert.AreEqual(typeof(short), binary.Left.Type);
            Assert.AreEqual(typeof(short), binary.Right.Type);
            var predicate = Expression.Lambda<Func<Rank, bool>>(comparison, rank).Compile();
            Assert.AreEqual(greaterThan, predicate(Rank.High));
            Assert.AreEqual(!greaterThan, predicate(Rank.Low));
            Assert.IsFalse(predicate(Rank.Medium));

            var wrapper = Expression.Parameter(typeof(RankWrapper), "wrapper");
            var wrapperComparison = ExposedKeysetPagination.Compare(wrapper, Expression.Constant(new RankWrapper(Rank.Medium)), greaterThan);
            var wrapperPredicate = Expression.Lambda<Func<RankWrapper, bool>>(wrapperComparison, wrapper).Compile();
            Assert.AreEqual(greaterThan, wrapperPredicate(new RankWrapper(Rank.High)));
            Assert.AreEqual(!greaterThan, wrapperPredicate(new RankWrapper(Rank.Low)));
            Assert.IsFalse(wrapperPredicate(new RankWrapper(Rank.Medium)));
        }

        [TestMethod]
        public void ApplyToQuery_EnumAndWrapper_UsesCursorValues()
        {
            var query = NewQuery().OrderBy(x => x.Rank).ThenByDescending(x => x.WrappedRank);
            pagination.ApplyToQuery(query, new { Rank = Rank.Medium, WrappedRank = new RankWrapper(Rank.Medium) });
            var predicate = GetPredicate(query);
            Assert.IsTrue(predicate(new Row { Rank = Rank.High, WrappedRank = new RankWrapper(Rank.High) }));
            Assert.IsTrue(predicate(new Row { Rank = Rank.Medium, WrappedRank = new RankWrapper(Rank.Low) }));
            Assert.IsFalse(predicate(new Row { Rank = Rank.Medium, WrappedRank = new RankWrapper(Rank.High) }));
            Assert.IsFalse(predicate(new Row { Rank = Rank.Medium, WrappedRank = new RankWrapper(Rank.Medium) }));
        }
    }
}
