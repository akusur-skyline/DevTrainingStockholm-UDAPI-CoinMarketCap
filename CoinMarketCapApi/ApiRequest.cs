namespace CoinMarketCapApi
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    internal sealed class ApiRequest
    {
        private ApiRequest(string element, string id, string symbol, int offset, int limit)
        {
            Element = element;
            Id = id;
            Symbol = symbol;
            Offset = offset;
            Limit = limit;
        }

        internal string Element { get; }
        internal string Id { get; }
        internal string Symbol { get; }
        internal int Offset { get; }
        internal int Limit { get; }

        internal static ApiRequest Parse(IReadOnlyDictionary<string, List<string>> query, bool listings)
        {
            var allowed = listings
                ? new[] { "element", "id", "symbol", "offset", "limit" }
                : new[] { "element", "id", "offset", "limit" };
            foreach (var pair in query)
            {
                if (!allowed.Contains(pair.Key, StringComparer.Ordinal))
                {
                    throw new ApiRequestException(400, "Unknown or inapplicable query parameter.");
                }

                if (pair.Value == null || pair.Value.Count != 1 || string.IsNullOrWhiteSpace(pair.Value[0]) || pair.Value[0].Length > 128)
                {
                    throw new ApiRequestException(400, "Query parameters must have exactly one nonempty value of at most 128 characters.");
                }
            }

            var element = Value(query, "element");
            if (element != null)
            {
                var ids = element.Split('/');
                if (ids.Length != 2 || !PositiveId(ids[0]) || !PositiveId(ids[1]))
                {
                    throw new ApiRequestException(400, "element must be positive agentId/elementId.");
                }
            }

            return new ApiRequest(element, Value(query, "id"), Value(query, "symbol"),
                Number(query, "offset", 0, 0, 1000000), Number(query, "limit", 100, 1, 500));
        }

        private static bool PositiveId(string value)
        {
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                && id > 0 && string.Equals(value, id.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        private static string Value(IReadOnlyDictionary<string, List<string>> query, string name)
        {
            return query.TryGetValue(name, out var values) ? values[0] : null;
        }

        private static int Number(IReadOnlyDictionary<string, List<string>> query, string name, int fallback, int minimum, int maximum)
        {
            var raw = Value(query, name);
            if (raw == null)
            {
                return fallback;
            }

            if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < minimum || value > maximum)
            {
                throw new ApiRequestException(400, $"{name} must be an integer from {minimum} to {maximum}.");
            }

            return value;
        }
    }

    internal sealed class ApiRequestException : Exception
    {
        internal ApiRequestException(int statusCode, string message) : base(message)
        {
            StatusCode = statusCode;
        }

        internal int StatusCode { get; }
    }
}
