# Deploying to DataMiner

`.github/workflows/deploy-to-dataminer.yml` builds the user-defined API with the DataMiner SDK, uploads the resulting `.dmapp` package to dataminer.services as a **volatile** artifact (it is not published to the Catalog) and deploys it to your DataMiner System.

## When it runs

| Trigger | Version that is deployed |
| --- | --- |
| Push to `main` | `A.B.C.<run number>`, where `A.B.C` are the first three numbers of `<Version>` in `CoinMarketCapApi/CoinMarketCapApi.csproj`. For `1.0.0` and run 12 that is `1.0.0.12`, shown in DataMiner as `1.0.0-CU12` |
| Push of a tag `A.B.C.D`, for example `1.0.0.20` | The tag, shown in DataMiner as `A.B.C-CU<D>` (`1.0.0-CU20`) |
| **Actions** > **Deploy to DataMiner** > **Run workflow** | Same rules as a push to the selected branch or tag |

Other branches, other tag formats and pull requests do not start a deployment. Deployments never overlap: a run waits for the running one to finish, and if several runs are waiting only the newest is kept. Re-running a run redeploys the same version.

Branch runs and tags share the same `-CU<number>` counter. When you start a new release line, increase `A.B.C` in the csproj, and give tags a number higher than the latest run number.

To release with a tag:

```powershell
git tag 1.0.0.20
git push origin 1.0.0.20
```

To deploy on every push to any branch, replace `main` with `'**'` under `branches` in the workflow. To deploy on tags only, remove the `branches` entry.

## One-time setup

1. Create a DataMiner System key in the [Admin app](https://admin.dataminer.services): open the DataMiner System, go to **Keys** and select **New key**. Creating keys requires the Admin role on the system, and the system must be connected to dataminer.services.
2. Store the key as the repository secret `DATAMINER_DEPLOY_KEY`. From a clone of this repository, run `gh secret set DATAMINER_DEPLOY_KEY` (it prompts for the value), or use **Settings** > **Secrets and variables** > **Actions**.

Until the secret exists, every run stops at its first step with *DATAMINER_DEPLOY_KEY is missing*. The key is only available to that check and to the upload and deploy step, never to the build steps.

The Skyline tools are pinned in the `env` section of the workflow (`PACKAGER_VERSION`, `CATALOG_UPLOAD_VERSION`, `DEPLOY_VERSION`). Change the versions there to upgrade them.

## Long file paths

The Postman example files under `postman/` have paths of almost 300 characters, more than Git for Windows handles by default. In this repository `core.longpaths` is enabled in the local Git configuration, and the workflow enables it before the checkout. On another Windows machine, clone with `git clone -c core.longpaths=true <url>`.

## Troubleshooting

| Symptom | Cause and fix |
| --- | --- |
| *DATAMINER_DEPLOY_KEY is missing* | Add the secret, then re-run the failed run. |
| *Filename too long* when cloning or adding files on Windows | Run `git config core.longpaths true` in the repository, or clone with `git clone -c core.longpaths=true <url>`. |
| The upload or deploy is rejected | The key is invalid or belongs to another DataMiner System. Create a new key for the right system and update the secret. |
| The deploy times out after 900 seconds | The DataMiner System must be online and connected to dataminer.services. If it is only slow, raise `--deploy-timeout-in-seconds` in the workflow. |
| *Deployment Failed with status Error* a few seconds after the deploy starts | DataMiner refused to install the package, most often because the DataMiner System is older than `MinimumRequiredDmVersion` in `CoinMarketCapApi/CoinMarketCapApi.csproj` (10.5.12.0, the first version with the `ResponseHeaders` the API returns). Upgrade the system, or check the deployment in the dataminer.services admin app for the exact reason. |
| *Expected exactly one .dmapp* or *Expected 1 package(s)* | The build did not produce exactly one package. Check the build step log. |
| A tag does not start a run | Only tags with four numbers (`A.B.C.D`) are built. |
