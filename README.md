# CoinMarketCap User-Defined API training exercise

A read-only API over **cached DataMiner element tables**, not a proxy to CoinMarketCap. It finds elements running `Exercise HTTP CoinMarketCap` **1.0.0.1** and exposes their latest listings and categories. It never reads the connector API key, raw HTTP response parameters, or request URL.

## Development pattern

The official `dataminer-user-defined-api-project` template supplies the SDK project and XML. `Script.OnApiTrigger` adapts DataMiner's request to `ApiEndpoint`, which validates inputs before creating an `IDms` connection. `MarketData` reads entire tables through `IDms`, validates their version and shape, and maps only allowlisted columns. `ApiRequest` owns parsing and bounds. All DataMiner work stays synchronous on the entry-point thread.

There are no sibling-repository dependencies. Target: **DataMiner 10.5.12 / 10.6.0 or later** (`MinimumRequiredDmVersion` 10.5.12.0: the endpoint sets `ResponseHeaders`, available from 10.5.12/10.6.0, and reads `QueryParameters`, available from 10.4.1/10.5.0), .NET Framework 4.8. The Automation Dev Pack is pinned to 10.6.10 (the API surface used is available there); `DataMinerSystem.Automation` is 1.2.1.3, Newtonsoft.Json is 13.0.4. Projects retain Skyline quality/security analyzers. The SDK's Automation target is x86; the offline NUnit host matches it.

## HTTP contract

| GET route below `/api/custom/` | Data |
|---|---|
| `coinmarketcap/v1/listings` | Table 1000, columns 1001-1009: ID, name, symbol, rank, price USD, market cap USD, 24h volume USD, 24h change %, last updated |
| `coinmarketcap/v1/categories` | Table 1100, columns 1101-1107: ID, name, title, token count, market cap USD, 24h volume USD, average 24h change % |

Both support `element=123/456`, `id=<primary key>`, `offset=0`, and `limit=100` (1-500). Listings also support exact case-insensitive `symbol=BTC`. Omit `element` to read all matching elements. Query names are case-sensitive; unknown, duplicate, empty, oversized and inapplicable parameters return 400. GET bodies must be empty.

Every row includes `element: {agentId, elementId, name, protocolVersion}`. Numeric cells are JSON numbers or null, never fabricated zeroes. Timestamps are copied from the connector. `retrievedAtUtc` is retrieval time, not evidence that the cached data is fresh.

Responses contain `data`, `total`, `offset`, `limit`, `nextOffset` (null at the end), and `retrievedAtUtc`. Rows are ordered by agent ID, element ID, then ordinal table key. **Follow `nextOffset`, not `data.length`.** Each request reads current tables; concurrent polling can shift offset boundaries. This is bounded response paging, not server-side table paging or an immutable snapshot. Prefer an element filter for larger systems and keep requests within the cloud's 29-second limit.

No matches return `200` with `data: []`; a specified nonexistent/nonmatching element returns 404. Unsupported protocol versions return 409 (the Production alias is resolved first). Inactive elements, unavailable/malformed tables and unexpected read failures return 503 with no partial result. Only GET is supported (405 with `Allow: GET`). Script errors use `{errors: [{title, detail}]}` without exception details; diagnostics go to the Automation log. DataMiner may reject requests before the script executes, using its own error envelope.

The authoritative, machine-readable contract is `postman\specs\coinmarketcap.openapi.json`. The generated v3 collection is under `postman\collections\CoinMarketCap Cached Data`; it adds maintained assertions and useful filter defaults. Regenerating it with `--force` overwrites those customizations, so review or reapply them after contract changes.

## Build, test and package

Install the .NET SDK, .NET Framework 4.8 targeting pack and official templates:

```powershell
dotnet new install Skyline.DataMiner.VisualStudioTemplates
dotnet test .\SLC-UDAPI-TrainingExerciseCoinMarketCap.sln --collect:"XPlat Code Coverage"
dotnet build .\SLC-UDAPI-TrainingExerciseCoinMarketCap.sln --warnaserror
dotnet format .\SLC-UDAPI-TrainingExerciseCoinMarketCap.sln --verify-no-changes --no-restore
dotnet build .\CoinMarketCapApi\CoinMarketCapApi.csproj -c Release --warnaserror
postman spec lint .\postman\specs\coinmarketcap.openapi.json --issueType=syntax
postman collection lint ".\postman\collections\CoinMarketCap Cached Data"
```

The pinned Skyline SDK 2.7.0 creates `CoinMarketCapApi.1.0.0.dmapp` under the project's output `DataMinerBuild` directory during **build**. This does not publish to Catalog or install anything. **Do not use `dotnet publish` for local packaging**: this SDK replaces that target with a Catalog upload. A probe of that target stopped at missing Catalog metadata before any upload; local release packaging is verified through `dotnet build` instead.

## Install and configure

1. Install the `.dmapp` on a compatible DataMiner System using its normal package installation flow. Confirm Automation script **CoinMarketCapApi** exists; do not rename the script without updating the API definitions.
2. In Cube's Automation API management, create **two static definitions** with the exact routes above, each targeting `CoinMarketCapApi`, method **OnApiTrigger**, input **Raw body**. Use no leading/trailing slash. The script dispatches by route and rejects other methods.
3. Configure the **UserDefinableApiEndpoint DxM**, HTTPS, and required indexing storage. The endpoint host need not be the Agent executing the script. Check route conflicts before activation.
4. Create an external bearer token allowed to invoke only these definitions; configure a suitable per-token/endpoint rate limit. Keep token secrets outside Git, logs and browser applications. **A token grants access to all data these routes expose; the optional element filter is not authorization.** Do not assume caller-specific element permissions are applied. Scope operational access accordingly.
5. Install the source connector and create/configure active elements on version 1.0.0.1. Poll them through the connector before querying. Updating its PID layout requires updating this mapper, tests and contract.
6. Keep API definitions and tokens in the operations team's recovery process: they live in indexing storage and are not covered by an ordinary DataMiner backup. The package does not provision definitions or tokens.

Example request (replace host; supply the bearer token through your client's secret store):

```http
GET https://dataminer.example.invalid/api/custom/coinmarketcap/v1/listings?element=123/456&symbol=BTC&limit=25
Authorization: Bearer <external-secret>
Accept: application/json
```

Configure collection variable `hostname` and provide `bearerToken` through a local secret/environment mechanism. Leave the checked-in token blank. Enable optional filters only after replacing example IDs. Run locally with `postman collection run ".\postman\collections\CoinMarketCap Cached Data" --no-report-events`. Nothing needs a shared Postman workspace or remote publication.

Postman CLI 1.85.0 can generate and lint these local artifacts without signing in. Its `init --json` writes an empty workspace ID, while workspace metadata lint requires a real cloud workspace ID. That unusable optional manifest is intentionally omitted rather than inventing an ID or creating a remote workspace. Use the explicit file paths above; cloud governance lint and workspace metadata lint are not part of local verification.

## Verification boundary

Offline tests exercise the real validation, mapping, serialization and IDms orchestration with mocked DataMiner interfaces. They cover both tables, multi-element identity, paging, missing/nonfinite values, version aliases, errors and no credential fields. XML has a separate XSD/ID-uniqueness check; a successful C# build does not validate deployment.

**No live DataMiner endpoint or credentials were supplied.** API route activation, authentication/authorization, token rate limits, HTTPS headers, real table reads, runtime dependency loading and end-to-end execution remain unverified. On an approved compatible QAOps/DataMiner environment, run the saved requests and verify 200/400/401/404/405/409/429/503 behavior, actual row counts/values, page boundaries and stale cache behavior. Do not equate offline mocks or `.dmapp` creation with that host-level evidence.
