namespace CoinMarketCapApi.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Moq;
    using Newtonsoft.Json.Linq;
    using Skyline.DataMiner.Automation;
    using Skyline.DataMiner.Core.DataMinerSystem.Common;
    using Skyline.DataMiner.Net.Apps.UserDefinableApis;
    using Skyline.DataMiner.Net.Apps.UserDefinableApis.Actions;

    public partial class EndpointTests
    {
        private Mock<IDms> dms = null!;
        private Mock<IDmsElement> element = null!;
        private Mock<IDmsTable> table = null!;

        [SetUp]
        public void SetUp()
        {
            dms = new Mock<IDms>(MockBehavior.Strict);
            element = CreateElement(1, 2, "Market", "1.0.0.1");
            table = new Mock<IDmsTable>(MockBehavior.Strict);
            table.Setup(t => t.GetRows()).Returns(new[]
            {
                new object[] { "1", "Bitcoin", "BTC", 1.0, 62000.25, 1000000.0, 200000.0, -2.5, "2026-11-09T12:00:00Z" },
                new object[] { "1027", "Ethereum", "ETH", 2.0, null!, 500000.0, 100000.0, 1.5, "" },
            });
            element.Setup(e => e.GetTable(1000)).Returns(table.Object);
            element.Setup(e => e.GetTable(1100)).Returns(table.Object);
            dms.Setup(d => d.GetElements()).Returns(new[] { element.Object });
        }

        [Test]
        public void Listings_ReturnsTypedCachedValuesAndElementIdentity()
        {
            var response = Handle();
            var body = JObject.Parse(response.ResponseBody);

            Assert.That(response.ResponseCode, Is.EqualTo(200));
            Assert.That((double)body["data"]![0]!["priceUsd"]!, Is.EqualTo(62000.25));
            Assert.That((double)body["data"]![0]!["change24hPercent"]!, Is.EqualTo(-2.5));
            Assert.That((int)body["data"]![0]!["element"]!["elementId"]!, Is.EqualTo(2));
            Assert.That(body["data"]![1]!["priceUsd"]!.Type, Is.EqualTo(JTokenType.Null));
            Assert.That(body["data"]![0]!["apiKey"], Is.Null);
        }

        [Test]
        public void Categories_MapsCategoryTableWithoutListingFields()
        {
            table.Setup(t => t.GetRows()).Returns(new[]
            {
                new object[] { "defi", "DeFi", "Decentralized Finance", 50.0, 123.5, 456.0, -1.25 },
            });

            var response = Handle(route: ApiEndpoint.CategoriesRoute);
            var row = JObject.Parse(response.ResponseBody)["data"]![0]!;

            Assert.That((double)row["tokenCount"]!, Is.EqualTo(50));
            Assert.That((string)row["title"]!, Is.EqualTo("Decentralized Finance"));
            Assert.That(row["symbol"], Is.Null);
            element.Verify(e => e.GetTable(1100), Times.Once);
            element.Verify(e => e.GetTable(1000), Times.Never);
        }

        [Test]
        public void Paging_IsDeterministicAndTerminates()
        {
            var first = JObject.Parse(Handle(Query(("limit", "1"))).ResponseBody);
            var second = JObject.Parse(Handle(Query(("limit", "1"), ("offset", "1"))).ResponseBody);
            var empty = JObject.Parse(Handle(Query(("offset", "2"))).ResponseBody);

            Assert.That((string)first["data"]![0]!["id"]!, Is.EqualTo("1"));
            Assert.That((int)first["nextOffset"]!, Is.EqualTo(1));
            Assert.That((string)second["data"]![0]!["id"]!, Is.EqualTo("1027"));
            Assert.That(second["nextOffset"]!.Type, Is.EqualTo(JTokenType.Null));
            Assert.That(empty["data"]!.Count(), Is.Zero);
            Assert.That((int)empty["total"]!, Is.EqualTo(2));
        }

        [Test]
        public void Filters_SelectExactElementAndCaseInsensitiveSymbol()
        {
            var response = Handle(Query(("element", "1/2"), ("symbol", "btc")));
            var body = JObject.Parse(response.ResponseBody);

            Assert.That(response.ResponseCode, Is.EqualTo(200));
            Assert.That((int)body["total"]!, Is.EqualTo(1));
            Assert.That((string)body["data"]![0]!["symbol"]!, Is.EqualTo("BTC"));
        }

        [Test]
        public void MissingElement_Returns404()
        {
            Assert.That(Handle(Query(("element", "1/99"))).ResponseCode, Is.EqualTo(404));
        }

        [Test]
        public void NoMatchingElements_ReturnsEmptySuccessfulCollection()
        {
            dms.Setup(d => d.GetElements()).Returns(Array.Empty<IDmsElement>());
            var response = Handle();
            Assert.That(response.ResponseCode, Is.EqualTo(200));
            Assert.That((int)JObject.Parse(response.ResponseBody)["total"]!, Is.Zero);
        }

        [Test]
        public void UnsupportedProtocolVersion_Returns409BeforeReadingTables()
        {
            element = CreateElement(1, 2, "Market", "2.0.0.1");
            dms.Setup(d => d.GetElements()).Returns(new[] { element.Object });
            Assert.That(Handle().ResponseCode, Is.EqualTo(409));
        }

        [Test]
        public void ProductionAlias_UsesResolvedVersion()
        {
            var production = new Mock<IDmsProtocol>();
            production.SetupGet(p => p.ReferencedVersion).Returns("1.0.0.1");
            element.SetupGet(e => e.Protocol.Version).Returns("Production");
            dms.Setup(d => d.GetProtocol(MarketData.ProtocolName, "Production")).Returns(production.Object);
            Assert.That(Handle().ResponseCode, Is.EqualTo(200));
        }

        [Test]
        public void UnavailableElement_Returns503WithoutPartialSuccess()
        {
            element.SetupGet(e => e.State).Returns(ElementState.Stopped);
            Assert.That(Handle().ResponseCode, Is.EqualTo(503));
        }

        [Test]
        public void UnexpectedFailure_IsLoggedButNotExposed()
        {
            Exception? logged = null;
            table.Setup(t => t.GetRows()).Throws(new InvalidOperationException("private upstream details"));
            var response = ApiEndpoint.Handle("Get", ApiEndpoint.ListingsRoute, "", Query(), () => dms.Object, ex => logged = ex);

            Assert.That(response.ResponseCode, Is.EqualTo(503));
            Assert.That(response.ResponseBody, Does.Not.Contain("private upstream details"));
            Assert.That(logged, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void MalformedSourceRow_Returns503RatherThanPublishingIncompleteData()
        {
            table.Setup(t => t.GetRows()).Returns(new[] { new object[] { "1" } });
            Assert.That(Handle().ResponseCode, Is.EqualTo(503));
        }

        [TestCase("NaN")]
        [TestCase("Infinity")]
        [TestCase("not-numeric")]
        public void InvalidNumericCell_IsNullRatherThanZeroOrJsonString(string value)
        {
            table.Setup(t => t.GetRows()).Returns(new[]
            {
                new object[] { "1", "Bitcoin", "BTC", 1.0, value, 0.0, 0.0, 0.0, "" },
            });
            var row = JObject.Parse(Handle().ResponseBody)["data"]![0]!;
            Assert.That(row["priceUsd"]!.Type, Is.EqualTo(JTokenType.Null));
            Assert.That((double)row["marketCapUsd"]!, Is.Zero);
        }

        [Test]
        public void MultipleElements_PreservesSameCoinIdFromDifferentElements()
        {
            var other = CreateElement(2, 1, "Other", "1.0.0.1");
            other.Setup(e => e.GetTable(1000)).Returns(table.Object);
            dms.Setup(d => d.GetElements()).Returns(new[] { other.Object, element.Object });
            var body = JObject.Parse(Handle(Query(("id", "1"))).ResponseBody);
            Assert.That((int)body["total"]!, Is.EqualTo(2));
            Assert.That((int)body["data"]![0]!["element"]!["agentId"]!, Is.EqualTo(1));
        }

        private static Mock<IDmsElement> CreateElement(int agentId, int id, string name, string version)
        {
            var result = new Mock<IDmsElement>();
            result.SetupGet(e => e.AgentId).Returns(agentId);
            result.SetupGet(e => e.Id).Returns(id);
            result.SetupGet(e => e.Name).Returns(name);
            result.SetupGet(e => e.Protocol.Name).Returns(MarketData.ProtocolName);
            result.SetupGet(e => e.Protocol.Version).Returns(version);
            result.SetupGet(e => e.State).Returns(ElementState.Active);
            return result;
        }

        private Skyline.DataMiner.Net.Apps.UserDefinableApis.Actions.ApiTriggerOutput Handle(
            Dictionary<string, List<string>>? query = null, string route = ApiEndpoint.ListingsRoute)
        {
            return ApiEndpoint.Handle("Get", route, "", query ?? Query(), () => dms.Object, _ => { });
        }

        private static Dictionary<string, List<string>> Query(params (string Key, string Value)[] values)
        {
            return values.ToDictionary(v => v.Key, v => new List<string> { v.Value });
        }
    }
}
