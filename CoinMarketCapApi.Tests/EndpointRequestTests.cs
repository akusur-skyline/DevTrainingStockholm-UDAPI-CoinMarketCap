namespace CoinMarketCapApi.Tests
{
    using System;
    using System.Collections.Generic;
    using Moq;
    using Skyline.DataMiner.Automation;
    using Skyline.DataMiner.Net.Apps.UserDefinableApis;
    using Skyline.DataMiner.Net.Apps.UserDefinableApis.Actions;

    public partial class EndpointTests
    {
        [TestCase("limit", "0")]
        [TestCase("limit", "501")]
        [TestCase("limit", "not-a-number")]
        [TestCase("offset", "-1")]
        [TestCase("offset", "2147483648")]
        [TestCase("element", "1")]
        [TestCase("element", "-1/2")]
        [TestCase("element", "1/0")]
        [TestCase("unknown", "value")]
        [TestCase("id", "")]
        public void InvalidQuery_Returns400WithoutReadingDataMiner(string key, string value)
        {
            var response = Handle(Query((key, value)));

            Assert.That(response.ResponseCode, Is.EqualTo(400));
            dms.Verify(d => d.GetElements(), Times.Never);
        }

        [TestCase("001/2", ApiEndpoint.ListingsRoute)]
        [TestCase("1/002", ApiEndpoint.ListingsRoute)]
        [TestCase("001/002", ApiEndpoint.ListingsRoute)]
        [TestCase("001/2", ApiEndpoint.CategoriesRoute)]
        [TestCase("1/002", ApiEndpoint.CategoriesRoute)]
        [TestCase("001/002", ApiEndpoint.CategoriesRoute)]
        public void NonCanonicalElementIds_Return400BeforeReadingDataMiner(string value, string route)
        {
            Assert.That(Handle(Query(("element", value)), route).ResponseCode, Is.EqualTo(400));
            dms.Verify(d => d.GetElements(), Times.Never);
        }

        [Test]
        public void DuplicateQueryParameter_Returns400()
        {
            var query = new Dictionary<string, List<string>> { ["limit"] = new List<string> { "1", "2" } };
            Assert.That(Handle(query).ResponseCode, Is.EqualTo(400));
        }

        [Test]
        public void Categories_RejectsInapplicableSymbolFilter()
        {
            Assert.That(Handle(Query(("symbol", "BTC")), ApiEndpoint.CategoriesRoute).ResponseCode, Is.EqualTo(400));
        }

        [Test]
        public void WrongMethod_Returns405AndAllowHeaderWithoutReadingDms()
        {
            var response = ApiEndpoint.Handle("Post", ApiEndpoint.ListingsRoute, "", Query(), () => throw new Exception(), _ => { });
            Assert.That(response.ResponseCode, Is.EqualTo(405));
            Assert.That(response.ResponseHeaders.AsDictionary()["Allow"], Is.EqualTo(new[] { "GET" }));
        }

        [Test]
        public void ScriptEntryPoint_ValidatesRequestBeforeAccessingEngine()
        {
            var engine = new Mock<IEngine>(MockBehavior.Strict);
            var response = new Script().OnApiTrigger(engine.Object, new ApiTriggerInput
            {
                RequestMethod = RequestMethod.Post,
                Route = ApiEndpoint.ListingsRoute,
            });
            Assert.That(response.ResponseCode, Is.EqualTo(405));
            engine.VerifyNoOtherCalls();
        }

        [Test]
        public void ScriptEntryPoint_PreservesDuplicateQueryValuesForValidation()
        {
            var engine = new Mock<IEngine>(MockBehavior.Strict);
            var query = new Mock<IQueryParameters>(MockBehavior.Strict);
            var values = new List<string> { "1", "2" };
            query.Setup(q => q.GetAllKeys()).Returns(new List<string> { "limit" });
            query.Setup(q => q.TryGetValues("limit", out values)).Returns(true);

            var response = new Script().OnApiTrigger(engine.Object, new ApiTriggerInput
            {
                RequestMethod = RequestMethod.Get,
                Route = ApiEndpoint.ListingsRoute,
                QueryParameters = query.Object,
            });

            Assert.That(response.ResponseCode, Is.EqualTo(400));
            engine.VerifyNoOtherCalls();
        }

        [Test]
        public void UnknownRoute_Returns404()
        {
            Assert.That(Handle(route: "coinmarketcap/v1/unknown").ResponseCode, Is.EqualTo(404));
        }

        [Test]
        public void RequestBody_IsRejected()
        {
            var response = ApiEndpoint.Handle("Get", ApiEndpoint.ListingsRoute, "{}", Query(), () => dms.Object, _ => { });
            Assert.That(response.ResponseCode, Is.EqualTo(400));
        }

        [Test]
        public void AbortRequest_IsNotConvertedIntoAnHttpError()
        {
            Assert.Throws<ScriptAbortException>(() => ApiEndpoint.Handle(
                "Get", ApiEndpoint.ListingsRoute, "", Query(), () => throw new ScriptAbortException("abort"), _ => { }));
        }
    }
}
