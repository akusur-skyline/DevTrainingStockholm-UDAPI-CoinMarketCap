namespace CoinMarketCapApi
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Skyline.DataMiner.Core.DataMinerSystem.Common;

    internal static class MarketData
    {
        internal const string ProtocolName = "Exercise HTTP CoinMarketCap";
        internal const string SupportedVersion = "1.0.0.1";

        internal static IReadOnlyDictionary<string, object>[] Read(IDms dms, ApiRequest request, bool listings)
        {
            var elements = dms.GetElements()
                .Where(e => string.Equals(e.Protocol.Name, ProtocolName, StringComparison.OrdinalIgnoreCase))
                .Where(e => request.Element == null || Identity(e) == request.Element)
                .OrderBy(e => e.AgentId).ThenBy(e => e.Id).ToArray();
            if (request.Element != null && elements.Length == 0)
            {
                throw new ApiRequestException(404, "No matching CoinMarketCap element found.");
            }

            return elements.SelectMany(e => ReadElement(dms, e, listings))
                .Where(row => request.Id == null || string.Equals((string)row["id"], request.Id, StringComparison.Ordinal))
                .Where(row => request.Symbol == null || string.Equals((string)row["symbol"], request.Symbol, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        private static IEnumerable<IReadOnlyDictionary<string, object>> ReadElement(IDms dms, IDmsElement element, bool listings)
        {
            var version = element.Protocol.Version;
            if (string.Equals(version, "Production", StringComparison.OrdinalIgnoreCase))
            {
                version = dms.GetProtocol(ProtocolName, version).ReferencedVersion;
            }

            if (!string.Equals(version, SupportedVersion, StringComparison.Ordinal))
            {
                throw new ApiRequestException(409, "A selected element uses an unsupported protocol version. Expected 1.0.0.1.");
            }

            if (element.State != ElementState.Active)
            {
                throw new ApiRequestException(503, "A selected element is not active.");
            }

            var rows = element.GetTable(listings ? 1000 : 1100).GetRows();
            if (rows == null || rows.Any(row => row == null || row.Length != (listings ? 9 : 7) || string.IsNullOrEmpty(Text(row[0]))))
            {
                throw new InvalidOperationException("The connector table does not match the supported schema.");
            }

            if (rows.Select(row => Text(row[0])).Distinct(StringComparer.Ordinal).Count() != rows.Length)
            {
                throw new InvalidOperationException("The connector table contains duplicate primary keys.");
            }

            var identity = new { agentId = element.AgentId, elementId = element.Id, name = element.Name, protocolVersion = version };
            return rows.OrderBy(row => Text(row[0]), StringComparer.Ordinal)
                .Select(row => Map(identity, row, listings)).ToArray();
        }

        private static IReadOnlyDictionary<string, object> Map(object identity, object[] row, bool listings)
        {
            if (listings)
            {
                return new Dictionary<string, object>
                {
                    ["element"] = identity,
                    ["id"] = Text(row[0]),
                    ["name"] = Text(row[1]),
                    ["symbol"] = Text(row[2]),
                    ["rank"] = Number(row[3]),
                    ["priceUsd"] = Number(row[4]),
                    ["marketCapUsd"] = Number(row[5]),
                    ["volume24hUsd"] = Number(row[6]),
                    ["change24hPercent"] = Number(row[7]),
                    ["lastUpdated"] = Text(row[8]),
                };
            }

            return new Dictionary<string, object>
            {
                ["element"] = identity,
                ["id"] = Text(row[0]),
                ["name"] = Text(row[1]),
                ["title"] = Text(row[2]),
                ["tokenCount"] = Number(row[3]),
                ["marketCapUsd"] = Number(row[4]),
                ["volume24hUsd"] = Number(row[5]),
                ["change24hPercent"] = Number(row[6]),
            };
        }

        private static string Identity(IDmsElement element)
        {
            return element.AgentId.ToString(CultureInfo.InvariantCulture) + "/" + element.Id.ToString(CultureInfo.InvariantCulture);
        }

        private static string Text(object value)
        {
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static object Number(object value)
        {
            return double.TryParse(Text(value), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && !double.IsNaN(number) && !double.IsInfinity(number) ? (object)number : null;
        }
    }
}
