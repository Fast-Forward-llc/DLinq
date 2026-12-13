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
        public int Id { get; set; }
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
    public void Interpolation_WithNonStringColumn_IsRejected()
    {
        var query = new SqlQuery<Customer>(new QueryProvider(new PostgresDialect()))
            .Select(c => new { Value = $"{c.Id}" });

        Assert.ThrowsExactly<NotSupportedException>(() => query.ToSql());
    }
}
