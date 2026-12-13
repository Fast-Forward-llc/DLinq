using System.ComponentModel.DataAnnotations.Schema;
using DLinq;

namespace DLinqTests;

[TestClass]
public class ProjectionInterpolationTests
{
    private class Customer
    {
        [Column("first_name")]
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        [Column("customer_id")]
        public int Id { get; set; }
        public decimal? Balance { get; set; }
        public DateTime Created { get; set; }
        public bool Active { get; set; }
    }

    private class Result
    {
        public string? FullName { get; set; }
        public int DepartmentId { get; set; }
    }

    [TestMethod]
    public void MemberInitializer_UsesMappedColumnsAndParameterizedCapturedStrings()
    {
        string? prefix = null;
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new Result { FullName = $"{prefix}: {c.FirstName} O'Brien {c.LastName}", DepartmentId = 7 });

        var (sql, parameters) = query.ToSql();

        Assert.AreEqual("SELECT (COALESCE(@p0, '') || ': ' || COALESCE(\"t1\".\"first_name\", '') || ' O''Brien ' || COALESCE(\"t1\".\"LastName\", '')) AS \"FullName\", @p1 AS \"DepartmentId\" FROM \"Customer\" AS \"t1\"", sql);
        var values = (IDictionary<string, object?>)parameters;
        Assert.AreEqual(2, values.Count);
        Assert.IsNull(values["p0"]);
        Assert.AreEqual(7, values["p1"]);
    }

    [TestMethod]
    public void AnonymousProjection_UsesSqlServerConcatenation()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new SqlServerDialect()))
            .Select(c => new { FullName = $"{c.FirstName} \u03a9 {c.LastName}" });

        var (sql, _) = query.ToSql();

        Assert.AreEqual("SELECT (COALESCE([t1].[first_name], N'') + N' \u03a9 ' + COALESCE([t1].[LastName], N'')) AS [FullName] FROM [Customer] AS [t1]", sql);
    }

    [TestMethod]
    public void ScalarProjection_HandlesEscapedBracesAndArgumentArray()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => $"{{{c.FirstName}}} {c.LastName} {c.FirstName} {c.LastName}");

        var (sql, _) = query.ToSql();

        Assert.AreEqual("SELECT ('{' || COALESCE(\"t1\".\"first_name\", '') || '} ' || COALESCE(\"t1\".\"LastName\", '') || ' ' || COALESCE(\"t1\".\"first_name\", '') || ' ' || COALESCE(\"t1\".\"LastName\", '')) FROM \"Customer\" AS \"t1\"", sql);
    }

    [TestMethod]
    public void SingleInterpolation_IsProjectedAsString()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new { Value = $"{c.FirstName}" });

        var (sql, _) = query.ToSql();

        Assert.AreEqual("SELECT (COALESCE(\"t1\".\"first_name\", '')) AS \"Value\" FROM \"Customer\" AS \"t1\"", sql);
    }

    [TestMethod]
    public void RepeatedFormatArgument_ReusesParameter()
    {
        string prefix = "Dr.";
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new { Value = string.Format("{0} {0} {1}", prefix, c.FirstName) });

        var (sql, parameters) = query.ToSql();

        Assert.AreEqual("SELECT (COALESCE(@p0, '') || ' ' || COALESCE(@p0, '') || ' ' || COALESCE(\"t1\".\"first_name\", '')) AS \"Value\" FROM \"Customer\" AS \"t1\"", sql);
        var values = (IDictionary<string, object?>)parameters;
        Assert.AreEqual(1, values.Count);
        Assert.AreEqual("Dr.", values["p0"]);
    }

    [TestMethod]
    public void Interpolation_WithFormatSpecifier_IsRejected()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new { Value = $"{c.Id:D4}" });

        Assert.ThrowsExactly<NotSupportedException>(() => query.ToSql());
    }

    [TestMethod]
    public void Interpolation_WithAlignment_IsRejected()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new { Value = $"{c.FirstName,10}" });

        Assert.ThrowsExactly<NotSupportedException>(() => query.ToSql());
    }

    [TestMethod]
    public void Interpolation_Postgres_ConvertsMixedAndNullableColumns()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new { Value = $"{c.FirstName}: {c.Id}, {c.Balance}, {c.Created}, {c.Active}" });

        var (sql, parameters) = query.ToSql();

        Assert.AreEqual("SELECT (COALESCE(\"t1\".\"first_name\", '') || ': ' || CONCAT('', \"t1\".\"customer_id\") || ', ' || CONCAT('', \"t1\".\"Balance\") || ', ' || CONCAT('', \"t1\".\"Created\") || ', ' || CONCAT('', \"t1\".\"Active\")) AS \"Value\" FROM \"Customer\" AS \"t1\"", sql);
        Assert.AreEqual(0, ((IDictionary<string, object?>)parameters).Count);
    }

    [TestMethod]
    public void Interpolation_SqlServer_ConvertsColumnsInMemberInitializer()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new SqlServerDialect()))
            .Select(c => new Result { FullName = $"{c.Id}: {c.Balance}" });

        var (sql, _) = query.ToSql();

        Assert.AreEqual("SELECT (CONCAT(N'', [t1].[customer_id]) + N': ' + CONCAT(N'', [t1].[Balance])) AS [FullName] FROM [Customer] AS [t1]", sql);
    }

    [TestMethod]
    public void Interpolation_ConvertsAndParameterizesCapturedNonStringValues()
    {
        int number = 42;
        int? missing = null;
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new { Value = $"{number}/{missing}/{c.Id}", DepartmentId = 7 });

        var (sql, parameters) = query.ToSql();

        Assert.AreEqual("SELECT (CONCAT('', @p0) || '/' || '' || '/' || CONCAT('', \"t1\".\"customer_id\")) AS \"Value\", @p1 AS \"DepartmentId\" FROM \"Customer\" AS \"t1\"", sql);
        var values = (IDictionary<string, object?>)parameters;
        Assert.AreEqual(2, values.Count);
        Assert.AreEqual(42, values["p0"]);
        Assert.AreEqual(7, values["p1"]);
    }

    [TestMethod]
    public void Interpolation_CapturedNullableValue_IsReevaluated()
    {
        int? number = null;
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => $"{number}/{c.Id}");

        var (nullSql, nullParameters) = query.ToSql();
        number = 42;
        var (valueSql, valueParameters) = query.ToSql();

        Assert.AreEqual("SELECT ('' || '/' || CONCAT('', \"t1\".\"customer_id\")) FROM \"Customer\" AS \"t1\"", nullSql);
        Assert.AreEqual(0, ((IDictionary<string, object?>)nullParameters).Count);
        Assert.AreEqual("SELECT (CONCAT('', @p0) || '/' || CONCAT('', \"t1\".\"customer_id\")) FROM \"Customer\" AS \"t1\"", valueSql);
        Assert.AreEqual(42, ((IDictionary<string, object?>)valueParameters)["p0"]);
    }

    [TestMethod]
    public void Interpolation_UnsupportedDialect_Throws()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new DummyDialect()))
            .Select(c => new { Value = $"{c.Id}" });

        var exception = Assert.ThrowsExactly<NotSupportedException>(() => query.ToSql());
        StringAssert.Contains(exception.Message, "Non-string interpolation");
    }

    [TestMethod]
    public void Interpolation_ScalarNonStringColumn_IsTranslated()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new SqlServerDialect()))
            .Select(c => $"{c.Id}");

        var (sql, _) = query.ToSql();

        Assert.AreEqual("SELECT (CONCAT(N'', [t1].[customer_id])) FROM [Customer] AS [t1]", sql);
    }
}
