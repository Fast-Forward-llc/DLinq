using Dapper;
using DLinq;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace DLinqIntegrationTests;

[TestClass]
public class ProjectionInterpolationIntegrationTests
{
    private readonly IConfiguration _config = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false)
        .AddJsonFile("appsettings.local.json", optional: false)
        .Build();

    private class InterpolationRow
    {
        public int Number { get; set; }
        public int? Missing { get; set; }
    }

    [TestMethod]
    public void Postgres_InterpolatesNumericAndNullValues()
    {
        int captured = 23;
        int? missing = null;
        var query = new SqlQuery<InterpolationRow>(new QueryProvider(new PostgresDialect()))
            .Select(row => $"{row.Number}|{row.Missing}|{captured}|{missing}");
        var (sql, parameters) = query.ToSql();
        using var connection = new NpgsqlConnection(_config["ConnectionStrings:postgres"]);

        var result = connection.QuerySingle<string>(
            "WITH \"InterpolationRow\" AS (SELECT 42 AS \"Number\", NULL::integer AS \"Missing\") " + sql,
            parameters);

        Assert.AreEqual("42||23|", result);
    }

    [TestMethod]
    public void SqlServer_InterpolatesNumericAndNullValues()
    {
        int captured = 23;
        int? missing = null;
        var query = new SqlQuery<InterpolationRow>(new QueryProvider(new SqlServerDialect()))
            .Select(row => $"{row.Number}|{row.Missing}|{captured}|{missing}");
        var (sql, parameters) = query.ToSql();
        using var connection = new SqlConnection(_config["ConnectionStrings:sqlserver"]);

        var result = connection.QuerySingle<string>(
            "WITH [InterpolationRow] AS (SELECT 42 AS [Number], CAST(NULL AS int) AS [Missing]) " + sql,
            parameters);

        Assert.AreEqual("42||23|", result);
    }
}
