namespace CoinMarketCapApi
{
    using Skyline.DataMiner.Automation;
    using System.Collections.Generic;
    using System.Linq;
    using Skyline.DataMiner.Core.DataMinerSystem.Automation;
    using Skyline.DataMiner.Net.Apps.UserDefinableApis.Actions;

    /// <summary>
    /// Represents a DataMiner user-defined API.
    /// </summary>
    public class Script
    {
        /// <summary>
        /// The API trigger.
        /// </summary>
        /// <param name="engine">Link with SLAutomation process.</param>
        /// <param name="requestData">Holds the API request data.</param>
        /// <returns>An object with the script API output data.</returns>
        [AutomationEntryPoint(AutomationEntryPointType.Types.OnApiTrigger)]
        public ApiTriggerOutput OnApiTrigger(IEngine engine, ApiTriggerInput requestData)
        {
            var query = requestData.QueryParameters?.GetAllKeys().ToDictionary(
                key => key,
                key =>
                {
                    requestData.QueryParameters.TryGetValues(key, out var values);
                    return values;
                }) ?? new Dictionary<string, List<string>>();
            return ApiEndpoint.Handle(
                requestData.RequestMethod.ToString(), requestData.Route, requestData.RawBody, query,
                () => engine.GetDms(), ex => engine.Log("OnApiTrigger|Unexpected exception: " + ex));
        }
    }
}