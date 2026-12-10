namespace CoinMarketCapApi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Newtonsoft.Json;
    using Skyline.DataMiner.Automation;
    using Skyline.DataMiner.Core.DataMinerSystem.Common;
    using Skyline.DataMiner.Net.Apps.UserDefinableApis.Actions;

    internal static class ApiEndpoint
    {
        internal const string ListingsRoute = "coinmarketcap/v1/listings";
        internal const string CategoriesRoute = "coinmarketcap/v1/categories";

        internal static ApiTriggerOutput Handle(string method, string route, string body,
            IReadOnlyDictionary<string, List<string>> query, Func<IDms> getDms, Action<Exception> log)
        {
            try
            {
                if (!string.Equals(method, "Get", StringComparison.OrdinalIgnoreCase))
                {
                    var rejected = Error(405, "Only GET is supported.");
                    rejected.ResponseHeaders.Add("Allow", "GET");
                    return rejected;
                }

                var listings = string.Equals(route, ListingsRoute, StringComparison.OrdinalIgnoreCase);
                if (!listings && !string.Equals(route, CategoriesRoute, StringComparison.OrdinalIgnoreCase))
                {
                    return Error(404, "Unknown route.");
                }

                if (!string.IsNullOrWhiteSpace(body))
                {
                    return Error(400, "GET requests must not contain a body.");
                }

                var request = ApiRequest.Parse(query, listings);
                var rows = MarketData.Read(getDms(), request, listings);
                return Json(200, new
                {
                    data = rows.Skip(request.Offset).Take(request.Limit).ToArray(),
                    offset = request.Offset,
                    limit = request.Limit,
                    total = rows.Length,
                    nextOffset = request.Offset + request.Limit < rows.Length ? (int?)(request.Offset + request.Limit) : null,
                    retrievedAtUtc = DateTime.UtcNow,
                });
            }
            catch (ApiRequestException ex)
            {
                return Error(ex.StatusCode, ex.Message);
            }
            catch (ScriptAbortException) { throw; }
            catch (ScriptForceAbortException) { throw; }
            catch (ScriptTimeoutException) { throw; }
            catch (Exception ex)
            {
                log(ex);
                return Error(503, "Cached element data is temporarily unavailable.");
            }
        }

        private static ApiTriggerOutput Error(int code, string detail)
        {
            return Json(code, new { errors = new[] { new { title = code == 400 ? "Invalid request" : "Request failed", detail } } });
        }

        private static ApiTriggerOutput Json(int code, object value)
        {
            var response = new ApiTriggerOutput { ResponseCode = code, ResponseBody = JsonConvert.SerializeObject(value) };
            response.ResponseHeaders.Add("Cache-Control", "no-store");
            return response;
        }
    }
}
