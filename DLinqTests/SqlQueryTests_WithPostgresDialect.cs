using Castle.Core.Resource;
using DLinq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Dynamic;
using System.Linq;
using System.Linq.Expressions;
using System.Text.Json;

namespace DLinqTests
{
    [TestClass]
    public class SqlQueryTests_WithPostgresDialect
    {
        private QueryProvider GetProvider() => new QueryProvider(new PostgresDialect());

        private class Person
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int Age { get; set; }
            public int CreatedByUserId { get; set; } = 1;
            public int ModifiedByUserId { get; set; } = 1;
        }

        [Table("person")]
        private class Person3 : Person
        {
            public int CreatedByUserId { get; set; } = 1;
            public int ModifiedByUserId { get; set; } = 1;
        }

        [Table("Users")]
        public class CreatedByUser
        {
            [Key]
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; set; }
            public string Name { get; set; }
        }

        public class ModifiedByUser : CreatedByUser { }

        private class Pet
        {
            public int Id { get; set; }
            public int OwnerId { get; set; }
            public string Name { get; set; }
        }
        [Table("person")]
        private class PersonPet
        {
            [Key]
            [Column("Id")]
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int PersonId { get; set; }
            public string PersonName { get; set; }
            public string PetName { get; set; }
        }

        private class PersonPetJoin
        {
            public Person Person { get; set; }
            public Pet Pet { get; set; }
        }

        private class Order
        {
            public int Id { get; set; }
            public int CustomerId { get; set; }
            public int ProductId { get; set; }
        }

        private class Customer
        {
            public int Id { get; set; }
            public string FirstName { get; set; }
            public string LastName { get; set; }
        }

        private class Product
        {
            public int Id { get; set; }
            public string Name { get; set; }
        }

        private class OrderInfo
        {
            public string CustomerName { get; set; }
            public string ProductName { get; set; }
        }

        [TestMethod]
        public void Select_All_Projection()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Customer>(provider).Select(c => new { FullName = c.FirstName + " " + c.LastName, DepartmentId = 7 });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine($"{sql}\r\n{JsonSerializer.Serialize(parameters)}");
            Assert.AreEqual("SELECT ((\"t1\".\"FirstName\" + @p0) + \"t1\".\"LastName\") AS \"FullName\", @p1 AS \"DepartmentId\" FROM \"Customer\" AS \"t1\"", sql);
        }

        [TestMethod]
        public void Select_All_Projection_WithExpression()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Customer>(provider).Select(c => new { FullName = $"{c.FirstName} {c.LastName}", DepartmentId = 7 });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine($"{sql}\r\n{JsonSerializer.Serialize(parameters)}");
            Assert.AreEqual("SELECT (COALESCE(\"t1\".\"FirstName\", '') || ' ' || COALESCE(\"t1\".\"LastName\", '')) AS \"FullName\", @p0 AS \"DepartmentId\" FROM \"Customer\" AS \"t1\"", sql);
            var parameterValues = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, parameterValues.Count);
            Assert.AreEqual(7, parameterValues["p0"]);
        }

        [TestMethod]
        public void Where()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => x.Age > 18);
            var (sql, parameters) = query.ToSql();
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.IsTrue(sql.Contains("Age"));
            Assert.AreEqual(1, ((IDictionary<string, object>)parameters).Count);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
        }

        [TestMethod]
        public void Where_Contains()
        {
            var ids = new[] { 1, 2, 3 };
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => ids.Contains(x.Id));
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.IsTrue(sql.Contains("Id"));
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Id\" IN (1, 2, 3)", sql);
        }

        [TestMethod]
        public void Where_NotContains()
        {
            var ids = new[] { 1, 2, 3 };
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => !ids.Contains(x.Id));
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("WHERE"));   
            Assert.IsTrue(sql.Contains("Id"));
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Id\" NOT IN (1, 2, 3)", sql);
        }

        [TestMethod]
        public void Where_StartsWith()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => x.Name.StartsWith("John"));
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Name\" LIKE @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("John%", paramDict["p0"]);
        }

        [TestMethod]
        public void Where_EndsWith()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => x.Name.EndsWith("son"));
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Name\" LIKE @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("%son", paramDict["p0"]);
        }

        [TestMethod]
        public void Where_StringContains()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => x.Name.Contains("oh"));
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Name\" LIKE @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("%oh%", paramDict["p0"]);
        }

        [TestMethod]
        public void OrderBy()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).OrderBy(x => x.Name);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("SELECT"));
        }

        [TestMethod]
        public void SkipTake()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Skip(5).Take(10);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("SELECT"));
        }

        [TestMethod]
        public void OrderBy_DynamicList_PlainColumnName_ResolvesFromFromType()
        {
            var provider = GetProvider();
            var orders = new List<DLinq.OrderBy>
            {
                new DLinq.OrderBy { Column = "Name", Direction = SortDir.Asc }
            };
            var query = new SqlQuery<Person>(provider).OrderBy(orders);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("ORDER BY"));
            Assert.IsTrue(sql.Contains("\"Name\""));
        }

        [TestMethod]
        public void OrderBy_DynamicList_DottedColumnName_ResolvesFromMatchingType()
        {
            var provider = GetProvider();
            var orders = new List<DLinq.OrderBy>
            {
                new DLinq.OrderBy { Column = "Pet.Name", Direction = SortDir.Desc }
            };
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((p, pet) => p.Id == pet.OwnerId)
                .OrderBy(orders);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("ORDER BY \"t2\".\"Name\" DESC"));
        }

        [TestMethod]
        public void OrderBy_DynamicList_MultipleColumns_AddsAllOrderBys()
        {
            var provider = GetProvider();
            var orders = new List<DLinq.OrderBy>
            {
                new DLinq.OrderBy { Column = "Name", Direction = SortDir.Asc },
                new DLinq.OrderBy { Column = "Age", Direction = SortDir.Desc }
            };
            var query = new SqlQuery<Person>(provider).OrderBy(orders);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("ORDER BY \"t1\".\"Name\" ASC, \"t1\".\"Age\" DESC"));
        }

        [TestMethod]
        public void OrderBy_DynamicList_UnknownClassName_Throws()
        {
            var provider = GetProvider();
            var orders = new List<DLinq.OrderBy>
            {
                new DLinq.OrderBy { Column = "Unknown.Name", Direction = SortDir.Asc }
            };
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.OrderBy(orders);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                // expected
            }
        }

        [TestMethod]
        public void OrderBy_DynamicList_IgnoresInvalidColumns()
        {
            var provider = GetProvider();
            var orders = new List<DLinq.OrderBy>
            {
                new DLinq.OrderBy { Column = "Unknown.Name", Direction = SortDir.Asc },
                new DLinq.OrderBy { Column = "NotAProperty", Direction = SortDir.Asc }
            };
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.OrderBy(orders, ignoreInvalidColumns: true);
                var (sql, parameters) = query.ToSql();
                Console.WriteLine(sql);
                Assert.IsFalse(sql.Contains("ORDER BY"));
            }
            catch (ArgumentException)
            {
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
        }

        [TestMethod]
        public void OrderBy_DynamicList_UnknownPropertyName_Throws()
        {
            var provider = GetProvider();
            var orders = new List<DLinq.OrderBy>
            {
                new DLinq.OrderBy { Column = "NotAProperty", Direction = SortDir.Asc }
            };
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.OrderBy(orders);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                // expected
            }
        }

        [TestMethod]
        public void OrderBy_DynamicList_NullEnumerable_Throws()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.OrderBy((List<DLinq.OrderBy>)null);
                Assert.Fail("Expected ArgumentNullException was not thrown.");
            }
            catch (ArgumentNullException)
            {
                // expected
            }
        }

        [TestMethod]
        public void Where_JsonObject_PlainEquality()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = "John"
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Name\" = @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("John", paramDict["p0"]);
        }

        [TestMethod]
        public void Where_JsonObject_MultiplePropertiesCombinedWithAnd()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = "John",
                ["Age"] = 18
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.IsTrue(sql.Contains("AND"));
            Assert.IsTrue(sql.Contains("\"Name\""));
            Assert.IsTrue(sql.Contains("\"Age\""));
        }

        [TestMethod]
        public void Where_JsonObject_CombinedWithOr()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = "John",
                ["Age"] = 18
            };
            var query = new SqlQuery<Person>(provider).Where(filter, "or");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains(" OR "));
        }

        [TestMethod]
        public void Where_JsonObject_OperatorObject_GreaterThan()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject
                {
                    ["op"] = "gt",
                    ["value"] = 18
                }
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
        }

        [TestMethod]
        public void Where_JsonObject_OperatorObject_LikeTilde()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = new System.Text.Json.Nodes.JsonObject
                {
                    ["op"] = "~",
                    ["value"] = "oh"
                }
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("LIKE"));
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("%oh%", paramDict["p0"]);
        }

        [TestMethod]
        public void Where_JsonObject_OperatorObject_StartsWith()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = new System.Text.Json.Nodes.JsonObject
                {
                    ["op"] = "sw",
                    ["value"] = "Jo"
                }
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("LIKE"));
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("Jo%", paramDict["p0"]);
        }

        [TestMethod]
        public void Where_JsonObject_OperatorObject_EndsWith()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = new System.Text.Json.Nodes.JsonObject
                {
                    ["op"] = "ew",
                    ["value"] = "hn"
                }
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("LIKE"));
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("%hn", paramDict["p0"]);
        }

        [TestMethod]
        public void Where_JsonObject_OperatorObject_StartsWith_NonStringColumn_Throws()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject
                {
                    ["op"] = "sw",
                    ["value"] = "1"
                }
            };
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.Where(filter);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                // expected
            }
        }

        [TestMethod]
        public void Where_JsonObject_Between_ProducesRange()
        {
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "bt", ["from"] = 18, ["to"] = 65 }
            };
            var query = new SqlQuery<Person>(GetProvider()).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("\"t1\".\"Age\" >= @p0 AND \"t1\".\"Age\" <= @p1"));
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual(65, paramDict["p1"]);
        }

        [TestMethod]
        public void Where_JsonObject_NotBetween_ProducesOutsideRange()
        {
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "nbt", ["from"] = 18, ["to"] = 65 }
            };
            var (sql, _) = new SqlQuery<Person>(GetProvider()).Where(filter).ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("\"t1\".\"Age\" < @p0 OR \"t1\".\"Age\" > @p1"));
        }

        [TestMethod]
        public void Where_JsonObject_BetweenExclusiveUpper_ProducesHalfOpenRange()
        {
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "btx", ["from"] = 18, ["to"] = 65 }
            };
            var (sql, parameters) = new SqlQuery<Person>(GetProvider()).Where(filter).ToSql();
            Assert.IsTrue(sql.Contains("\"t1\".\"Age\" >= @p0 AND \"t1\".\"Age\" < @p1"));
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual(65, paramDict["p1"]);
        }

        [TestMethod]
        public void Where_JsonObject_NotBetweenExclusiveUpper_ProducesInverseRange()
        {
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "nbtx", ["from"] = 18, ["to"] = 65 }
            };
            var (sql, _) = new SqlQuery<Person>(GetProvider()).Where(filter).ToSql();
            Assert.IsTrue(sql.Contains("\"t1\".\"Age\" < @p0 OR \"t1\".\"Age\" >= @p1"));
        }

        [TestMethod]
        public void Where_JsonObject_BetweenExclusiveUpper_OpenEnded()
        {
            var toOnly = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "btx", ["to"] = 65 }
            };
            var (sql, _) = new SqlQuery<Person>(GetProvider()).Where(toOnly).ToSql();
            Assert.IsTrue(sql.Contains("< @p0"));
            Assert.IsFalse(sql.Contains("<="));
            Assert.IsFalse(sql.Contains(">="));
        }

        private class Appointment
        {
            public int Id { get; set; }
            public DateTime ScheduledAt { get; set; }
        }

        [TestMethod]
        public void Where_JsonObject_Between_IsoDateStrings_ProducesDateRange()
        {
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["ScheduledAt"] = new System.Text.Json.Nodes.JsonObject
                {
                    ["op"] = "bt",
                    ["from"] = "2024-01-01T00:00:00",
                    ["to"] = "2024-12-31T23:59:59"
                }
            };
            var query = new SqlQuery<Appointment>(GetProvider()).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Appointment\" AS \"t1\"\r\nWHERE (\"t1\".\"ScheduledAt\" >= @p0 AND \"t1\".\"ScheduledAt\" <= @p1)", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(new DateTime(2024, 1, 1, 0, 0, 0), paramDict["p0"]);
            Assert.AreEqual(new DateTime(2024, 12, 31, 23, 59, 59), paramDict["p1"]);
        }

        [TestMethod]
        public void Where_JsonObject_Between_OpenEnded()
        {
            var fromOnly = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "bt", ["from"] = 18 }
            };
            var (sql1, _) = new SqlQuery<Person>(GetProvider()).Where(fromOnly).ToSql();
            Assert.IsTrue(sql1.Contains(">= @p0"));
            Assert.IsFalse(sql1.Contains("<="));

            var toOnly = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "bt", ["from"] = null, ["to"] = 65 }
            };
            var (sql2, _) = new SqlQuery<Person>(GetProvider()).Where(toOnly).ToSql();
            Assert.IsTrue(sql2.Contains("<= @p0"));
            Assert.IsFalse(sql2.Contains(">="));
        }

        [TestMethod]
        public void Where_JsonObject_Between_ReversedBounds_PassThrough()
        {
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Age"] = new System.Text.Json.Nodes.JsonObject { ["op"] = "bt", ["from"] = 65, ["to"] = 18 }
            };
            var (_, parameters) = new SqlQuery<Person>(GetProvider()).Where(filter).ToSql();
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(65, paramDict["p0"]);
            Assert.AreEqual(18, paramDict["p1"]);
        }

        [TestMethod]
        public void Where_JsonObject_Between_InvalidShapes_Throw()
        {
            var bad = new[]
            {
                new System.Text.Json.Nodes.JsonObject { ["op"] = "bt", ["value"] = 1, ["from"] = 1 },
                new System.Text.Json.Nodes.JsonObject { ["op"] = "bt", ["value"] = new System.Text.Json.Nodes.JsonArray(1, 2) },
                new System.Text.Json.Nodes.JsonObject { ["op"] = "bt", ["from"] = new System.Text.Json.Nodes.JsonArray(1) },
                new System.Text.Json.Nodes.JsonObject { ["op"] = "nbt", ["to"] = new System.Text.Json.Nodes.JsonObject() },
                new System.Text.Json.Nodes.JsonObject { ["op"] = "bt" }
            };
            foreach (var shape in bad)
            {
                var filter = new System.Text.Json.Nodes.JsonObject { ["Age"] = shape };
                try
                {
                    new SqlQuery<Person>(GetProvider()).Where(filter);
                    Assert.Fail("Expected ArgumentException was not thrown.");
                }
                catch (ArgumentException)
                {
                }
            }
        }

        [TestMethod]
        public void Where_JsonObject_ArrayValue_ProducesIn()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Id"] = new System.Text.Json.Nodes.JsonArray(1, 2, 3)
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("IN"));
        }

        [TestMethod]
        public void Where_JsonObject_NullValue_ProducesIsNull()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = null
            };
            var query = new SqlQuery<Person>(provider).Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("NULL"));
        }

        [TestMethod]
        public void Where_JsonObject_DottedColumnName_ResolvesFromJoinedType()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Pet.Name"] = "Fido"
            };
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((p, pet) => p.Id == pet.OwnerId)
                .Where(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("\"t2\".\"Name\""));
        }

        [TestMethod]
        public void Where_JsonObject_UnknownColumn_Throws()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["NotAProperty"] = "value"
            };
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.Where(filter);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                // expected
            }
        }

        [TestMethod]
        public void Where_JsonObject_IgnoresInvalidColumns()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["NotAProperty"] = "value",
                ["Name"] = "John"
            };
            var query = new SqlQuery<Person>(provider).Where(filter, "and", ignoreInvalidColumns: true);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("\"Name\""));
            Assert.IsFalse(sql.Contains("NotAProperty"));
        }

        [TestMethod]
        public void Where_JsonObject_InvalidCombineOperator_Throws()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = "John"
            };
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.Where(filter, "xor");
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                // expected
            }
        }

        [TestMethod]
        public void Where_JsonObject_NullFilter_Throws()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider);
            try
            {
                query.Where((System.Text.Json.Nodes.JsonObject)null);
                Assert.Fail("Expected ArgumentNullException was not thrown.");
            }
            catch (ArgumentNullException)
            {
                // expected
            }
        }

        [TestMethod]
        public void AndWhere_JsonObject_AppendsToBaseWhereWithAnd()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = "John"
            };
            var query = new SqlQuery<Person>(provider)
                .Where(x => x.Age > 18)
                .AndWhere(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0 AND \"t1\".\"Name\" = @p1", sql);
        }

        [TestMethod]
        public void OrWhere_JsonObject_AppendsToBaseWhereWithOr()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = "Admin"
            };
            var query = new SqlQuery<Person>(provider)
                .Where(x => x.Age > 18)
                .OrWhere(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0 OR \"t1\".\"Name\" = @p1", sql);
        }

        [TestMethod]
        public void AndWhere_JsonObject_MultiplePropertiesCombinedWithOrInternally()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Name"] = "John",
                ["Age"] = 18
            };
            var query = new SqlQuery<Person>(provider)
                .Where(x => x.Id > 0)
                .AndWhere(filter, "or");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("AND"));
            Assert.IsTrue(sql.Contains(" OR "));
        }

        [TestMethod]
        public void AndWhere_JsonObject_DottedColumnName_ResolvesFromJoinedType()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["Pet.Name"] = "Fido"
            };
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((p, pet) => p.Id == pet.OwnerId)
                .Where(x => x.Age > 18)
                .AndWhere(filter);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("\"t2\".\"Name\""));
        }

        [TestMethod]
        public void AndWhere_JsonObject_UnknownColumn_Throws()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["NotAProperty"] = "value"
            };
            var query = new SqlQuery<Person>(provider).Where(x => x.Age > 18);
            try
            {
                query.AndWhere(filter);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                // expected
            }
        }

        [TestMethod]
        public void AndWhere_JsonObject_IgnoresInvalidColumns()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["NotAProperty"] = "value",
                ["Name"] = "John"
            };
            var query = new SqlQuery<Person>(provider)
                .Where(x => x.Age > 18)
                .AndWhere(filter, "and", ignoreInvalidColumns: true);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.IsTrue(sql.Contains("\"Name\""));
            Assert.IsFalse(sql.Contains("NotAProperty"));
        }

        [TestMethod]
        public void OrWhere_JsonObject_UnknownColumn_Throws()
        {
            var provider = GetProvider();
            var filter = new System.Text.Json.Nodes.JsonObject
            {
                ["NotAProperty"] = "value"
            };
            var query = new SqlQuery<Person>(provider).Where(x => x.Age > 18);
            try
            {
                query.OrWhere(filter);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                // expected
            }
        }

        [TestMethod]
        public void AndWhere_JsonObject_NullFilter_Throws()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => x.Age > 18);
            try
            {
                query.AndWhere((System.Text.Json.Nodes.JsonObject)null);
                Assert.Fail("Expected ArgumentNullException was not thrown.");
            }
            catch (ArgumentNullException)
            {
                // expected
            }
        }

        [TestMethod]
        public void OrWhere_JsonObject_NullFilter_Throws()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).Where(x => x.Age > 18);
            try
            {
                query.OrWhere((System.Text.Json.Nodes.JsonObject)null);
                Assert.Fail("Expected ArgumentNullException was not thrown.");
            }
            catch (ArgumentNullException)
            {
                // expected
            }
        }

        [TestMethod]
        public void ToInsertSql()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider);
            var (sql, parameters) = query.ToInsertSql(new Person { Name = "Test", Age = 20 });
            Console.WriteLine(sql);
            Assert.IsTrue(sql.StartsWith("INSERT INTO"));
        }

        [TestMethod]
        public void ToUpdateSql()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider);
            var (sql, parameters) = query.ToUpdateSql(new Person { Id = 1, Name = "Test", Age = 21 });
            Console.WriteLine(sql);
            Assert.IsTrue(sql.StartsWith("UPDATE"));
        }

        [TestMethod]
        public void ToDeleteSql()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider);
            var (sql, parameters) = query.ToDeleteSql(x => x.Id == 1);
            Console.WriteLine(sql);
            Assert.IsTrue(sql.StartsWith("DELETE FROM"));
        }

        [TestMethod]
        public void ToInsertSql_GeneratesFullSql()
        {
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToInsertSql(new TestEntity { Id = 1, Name = "abc" });
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "INSERT INTO \"DummyTable\"");
            StringAssert.Contains(sql, "\"Id\"");
            StringAssert.Contains(sql, "\"Name\"");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, paramDict["@Id"]);
            Assert.AreEqual("abc", paramDict["@Name"]);
        }

        [TestMethod]
        public void ToUpdateSql_GeneratesFullSql()
        {
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToUpdateSql(new TestEntity { Id = 1, Name = "abc" });
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "UPDATE \"DummyTable\"");
            StringAssert.Contains(sql, "SET \"Name\" = @Name");
            StringAssert.Contains(sql, "WHERE \"Id\" = @p0");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, paramDict["@p0"]);
            Assert.AreEqual("abc", paramDict["@Name"]);
        }

        [TestMethod]
        public void ToUpdateSql_WithConstantPredicate()
        {
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToUpdateSql(new TestEntity { Id = 1, Name = "abc" }, x => x.Id == 1);
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "UPDATE \"DummyTable\"");
            StringAssert.Contains(sql, "SET \"Name\" = @Name");
            StringAssert.Contains(sql, "WHERE \"Id\" = @p0");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, paramDict["@p0"]);
            Assert.AreEqual("abc", paramDict["@Name"]);
        }

        [TestMethod]
        public void ToUpdateSql_WithVariablePredicate()
        {
            var idValue = 1;
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToUpdateSql(new TestEntity { Id = 1, Name = "abc" }, x => x.Id == idValue);
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "UPDATE \"DummyTable\"");
            StringAssert.Contains(sql, "SET \"Name\" = @Name");
            StringAssert.Contains(sql, "WHERE \"Id\" = @p0");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, paramDict["@p0"]);
            Assert.AreEqual("abc", paramDict["@Name"]);
        }

        [TestMethod]
        public void ToUpdateSql_WithMemberPredicate()
        {
            var idValue = 1;
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToUpdateSql(new TestEntity { Id = 1, Name = "abc" }, x => x.Id == idValue && x.Age > 0);
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "UPDATE \"DummyTable\"");
            StringAssert.Contains(sql, "SET \"Name\" = @Name");
            StringAssert.Contains(sql, "\"Id\" = @p0");
            StringAssert.Contains(sql, "\"Age\" > @p1");
            StringAssert.Contains(sql, "AND");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, paramDict["@p0"]);
            Assert.AreEqual(0, paramDict["@p1"]);
            Assert.AreEqual("abc", paramDict["@Name"]);
        }

        [TestMethod]
        public void ToUpdateSql_WithComplexPredicate()
        {
            var idValues = new[] { 1, 2, 3 };
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToUpdateSql(new TestEntity { Id = 1, Name = "abc" }, x => idValues.Contains(x.Id));
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "UPDATE \"DummyTable\"");
            StringAssert.Contains(sql, "SET \"Name\" = @Name");
            StringAssert.Contains(sql, "IN (1, 2, 3)");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("abc", paramDict["@Name"]);
        }

        [TestMethod]
        public void ToDeleteSql_GeneratesFullSql_WithPredicate()
        {
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToDeleteSql(x => x.Id == 1);
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "DELETE FROM \"DummyTable\"");
            StringAssert.Contains(sql, "WHERE \"Id\" = @p0");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, paramDict["@p0"]);
        }

        [TestMethod]
        public void ToDeleteSql_GeneratesFullSql_WithGtPredicate()
        {
            var query = new SqlQuery<TestEntity>(new QueryProvider(new PostgresDialect()));
            var (sql, parameters) = query.ToDeleteSql(x => x.Id > 1);
            Console.WriteLine(sql);
            StringAssert.Contains(sql, "DELETE FROM \"DummyTable\"");
            StringAssert.Contains(sql, "WHERE \"Id\" > @p0");
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(1, paramDict["@p0"]);
        }

        [TestMethod]
        public void Join()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((Person, pet) => Person.Id == pet.OwnerId)
                .Select<Person,Pet>((p,pt) => new { PersonName = p.Name, PetName = pt.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"PetName\" FROM \"Person\" AS \"t1\" "
                +"INNER JOIN \"Pet\" AS \"t2\" ON \"t1\".\"Id\" = \"t2\".\"OwnerId\"", sql);
        }

        [TestMethod]
        public void Join_WithMultipleConditions()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId && pet.Name != null)
                .Select<Person, Pet>((p, pt) => new { PersonName = p.Name, PetName = pt.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"PetName\" FROM \"Person\" AS \"t1\" "
                +"INNER JOIN \"Pet\" AS \"t2\" ON (\"t1\".\"Id\" = \"t2\".\"OwnerId\" AND \"t2\".\"Name\" IS NOT NULL)"
                , sql);
        }

        [TestMethod]
        public void Join_ChainedWithWhereAndSelect()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId)
                .Where(x => x.Age > 18)
                .Select<Person, Pet>((p, pt) => new { PersonName = p.Name, PetName = pt.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"PetName\" FROM \"Person\" AS \"t1\" "
                + "INNER JOIN \"Pet\" AS \"t2\" ON \"t1\".\"Id\" = \"t2\".\"OwnerId\"\r\n"
                + "WHERE \"t1\".\"Age\" > @p0"
                , sql);
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.IsTrue(sql.Contains("Age"));
        }

        [TestMethod]
        public void Join_MultipleOfSameTable()
        {
            var minAge = 18;
            var provider = GetProvider();
            var query = new SqlQuery<Person3>(provider)
                .Where(p => p.Age > minAge)
                .Join<CreatedByUser>((person, user) => person.CreatedByUserId == user.Id)
                .Join<ModifiedByUser>((person, user) => person.ModifiedByUserId == user.Id)
                .Select<Person3, CreatedByUser, ModifiedByUser>((p,c,m) => new { PersonName = p.Name, CreatedByUser = c.Name, ModifiedByUser = m.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"CreatedByUser\", \"t3\".\"Name\" AS \"ModifiedByUser\" FROM \"person\" AS \"t1\" "
                +"INNER JOIN \"Users\" AS \"t2\" ON \"t1\".\"CreatedByUserId\" = \"t2\".\"Id\" "
                + "INNER JOIN \"Users\" AS \"t3\" ON \"t1\".\"ModifiedByUserId\" = \"t3\".\"Id\"\r\n"
                + "WHERE \"t1\".\"Age\" > @p0"
                , sql);
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.IsTrue(sql.Contains("Age"));
        }

        [TestMethod]
        public void Join_MultipleOfSameTable_MapSchema()
        {
            var minAge = 18;
            var provider = GetProvider();
            provider.Translator.Entity2TableMapper = (entityName, tableName) =>
            {
                return "schema." + tableName;
            };
            var query = new SqlQuery<Person3>(provider)
                .Where(p => p.Age > minAge)
                .Join<CreatedByUser>((person, user) => person.CreatedByUserId == user.Id)
                .Join<ModifiedByUser>((person, user) => person.ModifiedByUserId == user.Id)
                .Select<Person3, CreatedByUser, ModifiedByUser>((p, c, m) => new { PersonName = p.Name, CreatedByUser = c.Name, ModifiedByUser = m.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"CreatedByUser\", \"t3\".\"Name\" AS \"ModifiedByUser\" FROM \"schema\".\"person\" AS \"t1\" "
                + "INNER JOIN \"schema\".\"Users\" AS \"t2\" ON \"t1\".\"CreatedByUserId\" = \"t2\".\"Id\" "
                + "INNER JOIN \"schema\".\"Users\" AS \"t3\" ON \"t1\".\"ModifiedByUserId\" = \"t3\".\"Id\"\r\n"
                + "WHERE \"t1\".\"Age\" > @p0"
                , sql);
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.IsTrue(sql.Contains("Age"));
        }

        [TestMethod]
        public void Join_MultipleWithSurrogates()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person3>(provider)
                .Join<Person3, ModifiedByUser>((person, modifiedByUser) => person.ModifiedByUserId == modifiedByUser.Id)
                .Join<Person3, CreatedByUser>((person, createdByUser) => person.CreatedByUserId == createdByUser.Id)
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId)
                .Where((person) => person.Age > 18)
                .Select<Person3, Pet, CreatedByUser, ModifiedByUser>((person, pet, cu, mu) => new { PersonName = person.Name, PetName = pet.Name, CreatedByUser = cu.Name, ModifiedByUser = mu.Name });

            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t4\".\"Name\" AS \"PetName\", \"t3\".\"Name\" AS \"CreatedByUser\", \"t2\".\"Name\" AS \"ModifiedByUser\" "
                +"FROM \"person\" AS \"t1\" "
                +"INNER JOIN \"Users\" AS \"t2\" ON \"t1\".\"ModifiedByUserId\" = \"t2\".\"Id\" "
                +"INNER JOIN \"Users\" AS \"t3\" ON \"t1\".\"CreatedByUserId\" = \"t3\".\"Id\" "
                + "INNER JOIN \"Pet\" AS \"t4\" ON \"t1\".\"Id\" = \"t4\".\"OwnerId\"\r\n"
                + "WHERE \"t1\".\"Age\" > @p0"
                , sql);
            Assert.IsTrue(sql.Contains("WHERE"));
            Assert.IsTrue(sql.Contains("Age"));
        }

        [TestMethod]
        public void FromFunction()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).FromFunction("GetPeople");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"GetPeople\"() AS \"t1\"", sql);
        }

        [TestMethod]
        public void FromFunction_WithPositionalParams()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).FromFunction("GetPeople", "John", 19);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"GetPeople\"(@p0, @p1) AS \"t1\"", sql);
        }

        [TestMethod]
        public void FromFunction_WithPositionalParams_AndPredicate()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider).FromFunction("GetPeople", "John", 19)
                .Where(x => x.Age > 18);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"GetPeople\"(@p0, @p1) AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p2", sql);
        }

        [TestMethod]
        public void FromFunction_JoinWithMultipleConditions_ToPersonProjection()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .FromFunction("GetPeople", "John")
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId && pet.Name != null)
                .Select((p) => new Person { Name = p.Name, Age = 4 });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT \"t1\".\"Name\" AS \"Name\", @p1 AS \"Age\" FROM \"GetPeople\"(@p0) AS \"t1\" INNER JOIN \"Pet\" AS \"t2\" ON (\"t1\".\"Id\" = \"t2\".\"OwnerId\" AND \"t2\".\"Name\" IS NOT NULL)", sql);
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("John", paramDict["p0"]);
        }

        [TestMethod]
        public void FromFunction_JoinWithMultipleConditions()
        {
            var firstName = "John";
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .FromFunction("GetPeopleByFirstName", firstName)
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId && pet.Name != null);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"GetPeopleByFirstName\"(@p0) AS \"t1\" INNER JOIN \"Pet\" AS \"t2\" ON (\"t1\".\"Id\" = \"t2\".\"OwnerId\" AND \"t2\".\"Name\" IS NOT NULL)", sql);
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("John", paramDict["p0"]);
        }

        [Table("DummyTable")]
        private class TestEntity
        {
            [Key]
            public int Id { get; set; }
            public string Name { get; set; }
            public int Age { get; set; }
        }

        [TestMethod]
        public void AndWhere_WithoutBaseWhere_GeneratesSingleWhereClause()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .AndWhere(x => x.Age > 18);
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
        }

        [TestMethod]
        public void OrWhere_WithoutBaseWhere_GeneratesSingleWhereClause()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .OrWhere(x => x.Name == "John");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Name\" = @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual("John", paramDict["p0"]);
        }

        [TestMethod]
        public void Where_AndWhere_CombinesWithAndOperator()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Where(x => x.Age > 18)
                .AndWhere(x => x.Name == "John");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0 AND \"t1\".\"Name\" = @p1", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual("John", paramDict["p1"]);
        }

        [TestMethod]
        public void Where_OrWhere_CombinesWithOrOperator()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Where(x => x.Age > 18)
                .OrWhere(x => x.Name == "John");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0 OR \"t1\".\"Name\" = @p1", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual("John", paramDict["p1"]);
        }

        [TestMethod]
        public void Where_AndWhere_OrWhere_CombinesInOrder()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Where(x => x.Age > 18)
                .AndWhere(x => x.Age < 65)
                .OrWhere(x => x.Name == "Admin");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0 AND \"t1\".\"Age\" < @p1 OR \"t1\".\"Name\" = @p2", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual(65, paramDict["p1"]);
            Assert.AreEqual("Admin", paramDict["p2"]);
        }

        [TestMethod]
        public void AndWhere_ChainedMultiple_CombinesAllWithAnd()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .AndWhere(x => x.Age > 18)
                .AndWhere(x => x.Age < 65)
                .AndWhere(x => x.Name == "John");
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual("SELECT * FROM \"Person\" AS \"t1\"\r\nWHERE \"t1\".\"Age\" > @p0 AND \"t1\".\"Age\" < @p1 AND \"t1\".\"Name\" = @p2", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual(65, paramDict["p1"]);
            Assert.AreEqual("John", paramDict["p2"]);
        }

        [TestMethod]
        public void AndWhere_WithJoin_AppliesWhereAfterJoin()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId)
                .AndWhere(x => x.Age > 18)
                .Select<Person, Pet>((p, pt) => new { PersonName = p.Name, PetName = pt.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"PetName\" FROM \"Person\" AS \"t1\" "
                + "INNER JOIN \"Pet\" AS \"t2\" ON \"t1\".\"Id\" = \"t2\".\"OwnerId\"\r\n"
                + "WHERE \"t1\".\"Age\" > @p0", sql);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
        }

        [TestMethod]
        public void AndWhere_TwoJoins_ReferencingAllThreeEntities()
        {
            var provider = GetProvider();
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId)
                .Join<CreatedByUser>((person, user) => person.CreatedByUserId == user.Id)
                .Where(person => person.Name != null)
                .AndWhere<Pet, CreatedByUser>((person, pet, user) =>
                    person.Age > 18 && pet.Name != null && user.Id > 0)
                .Select<Person, Pet, CreatedByUser>((p, pt, u) =>
                    new { PersonName = p.Name, PetName = pt.Name, UserName = u.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"PetName\", \"t3\".\"Name\" AS \"UserName\" "
                + "FROM \"Person\" AS \"t1\" "
                + "INNER JOIN \"Pet\" AS \"t2\" ON \"t1\".\"Id\" = \"t2\".\"OwnerId\" "
                + "INNER JOIN \"Users\" AS \"t3\" ON \"t1\".\"CreatedByUserId\" = \"t3\".\"Id\"\r\n"
                + "WHERE \"t1\".\"Name\" IS NOT NULL AND (\"t1\".\"Age\" > @p0 AND \"t2\".\"Name\" IS NOT NULL AND \"t3\".\"Id\" > @p1)", sql);
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual(0, paramDict["p1"]);
        }

        [TestMethod]
        public void AndWhere_TwoJoins_ThreeEntities_CustomMapping()
        {
            var provider = GetProvider();
            provider.Translator.Entity2TableMapper = (entityName, tableName) =>
            {
                return "schema." + tableName;
            };
            var query = new SqlQuery<Person>(provider)
                .Join<Pet>((person, pet) => person.Id == pet.OwnerId)
                .Join<CreatedByUser>((person, user) => person.CreatedByUserId == user.Id)
                .Where(person => person.Name != null)
                .AndWhere<Pet, CreatedByUser>((person, pet, user) =>
                    person.Age > 18 && pet.Name != null && user.Id > 0)
                .Select<Person, Pet, CreatedByUser>((p, pt, u) =>
                    new { PersonName = p.Name, PetName = pt.Name, UserName = u.Name });
            var (sql, parameters) = query.ToSql();
            Console.WriteLine(sql);
            Assert.AreEqual(
                "SELECT \"t1\".\"Name\" AS \"PersonName\", \"t2\".\"Name\" AS \"PetName\", \"t3\".\"Name\" AS \"UserName\" "
                + "FROM \"schema\".\"Person\" AS \"t1\" "
                + "INNER JOIN \"schema\".\"Pet\" AS \"t2\" ON \"t1\".\"Id\" = \"t2\".\"OwnerId\" "
                + "INNER JOIN \"schema\".\"Users\" AS \"t3\" ON \"t1\".\"CreatedByUserId\" = \"t3\".\"Id\"\r\n"
                + "WHERE \"t1\".\"Name\" IS NOT NULL AND (\"t1\".\"Age\" > @p0 AND \"t2\".\"Name\" IS NOT NULL AND \"t3\".\"Id\" > @p1)", sql);
            Assert.IsTrue(parameters is ExpandoObject);
            var paramDict = (IDictionary<string, object>)parameters;
            Assert.AreEqual(18, paramDict["p0"]);
            Assert.AreEqual(0, paramDict["p1"]);
        }



        private class Department
        {
            public int Id { get; set; }
            public string Name { get; set; }
        }

        private class Employee
        {
            public int Id { get; set; }
            public int DepartmentId { get; set; }
            public string Name { get; set; }
        }

        private class EmployeeDepartment
        {
            public string EmployeeName { get; set; }
            public string DepartmentName { get; set; }
        }




    }
}
