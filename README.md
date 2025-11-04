## Azure App Service + Application Insights (C# sample)

This sample demonstrates how application instrumentation works with Application Insights for an Azure App Service web app using ASP.NET Core (.NET 8).

The app emits:
- Request telemetry (automatic)
- Dependency telemetry via outbound HTTP
- Custom events and custom metrics
- Exceptions (intentional endpoint)

It is designed to be easy to follow and to deploy.

### Repo structure

- `AppInsightsDemo.csproj`: Project file
- `Program.cs`: Minimal API with instrumentation
- `Services/ExternalService.cs`: Example dependency call
- `appsettings.json`: Local configuration (optional)
- `Properties/launchSettings.json`: Local run profiles

---

## Prerequisites

- .NET 8 SDK
- Azure CLI (`az`) logged in: `az login`
- An Azure subscription and resource group

---

## 1) Create Azure resources

Replace values as needed. Names must be globally unique where noted.

```powershell
$RG_NAME = "rg-appinsights-demo"
$LOCATION = "eastus"
$PLAN_NAME = "asp-appinsights-demo"
$WEBAPP_NAME = "webapp-ai-demo-$(Get-Random)"   # must be globally unique
$AI_NAME = "appi-ai-demo-$(Get-Random)"         # must be globally unique

az group create -n $RG_NAME -l $LOCATION

# App Service Plan (Linux, Basic SKU)
az appservice plan create -g $RG_NAME -n $PLAN_NAME --sku B1 --is-linux

# Web App (Linux, .NET 8)
az webapp create -g $RG_NAME -p $PLAN_NAME -n $WEBAPP_NAME --runtime "DOTNET|8.0"

# Application Insights (workspace-based)
az monitor app-insights component create -g $RG_NAME -l $LOCATION -a $AI_NAME --kind web -o none

# Get the connection string
$AI_CONN_STR = az monitor app-insights component show -g $RG_NAME -a $AI_NAME --query connectionString -o tsv

# Configure the Web App with the AI connection string
az webapp config appsettings set -g $RG_NAME -n $WEBAPP_NAME --settings APPLICATIONINSIGHTS_CONNECTION_STRING="$AI_CONN_STR"
```

Notes:
- The Application Insights SDK uses the `APPLICATIONINSIGHTS_CONNECTION_STRING` setting to send telemetry. No additional permissions are needed to ingest telemetry.
- If you prefer, you can also put the connection string in `appsettings.json` for local runs.

---

## 2) Build and run locally (optional)

```powershell
dotnet restore
dotnet run
# Open http://localhost:5248 (or the port shown in console)
```

Try these endpoints locally:
- `/` basic health/info
- `/work` makes an outbound HTTP call and emits custom event/metric
- `/error` throws an exception for demonstration

When running locally, you can set the connection string using an environment variable:

```powershell
$env:APPLICATIONINSIGHTS_CONNECTION_STRING = "<your-connection-string>"
```

---

## 3) Deploy to Azure

Use Zip Deploy from your machine:

```powershell
dotnet publish -c Release -o publish
if (Test-Path site.zip) { Remove-Item site.zip }
Compress-Archive -Path publish\* -DestinationPath site.zip

az webapp deploy -g $RG_NAME -n $WEBAPP_NAME --type zip --src-path site.zip
```

Browse your site:

```powershell
"https://$WEBAPP_NAME.azurewebsites.net" | Write-Output
```

Hit endpoints to generate telemetry:
- `https://<webapp-name>.azurewebsites.net/`
- `https://<webapp-name>.azurewebsites.net/work`
- `https://<webapp-name>.azurewebsites.net/error`

---

## 4) View telemetry in Application Insights

In the Azure Portal:
- Go to your Application Insights resource
- Use "Live Metrics" to see incoming requests and dependencies in real time
- Use "Application Map" to visualize the web app and its dependency calls
- Use "Transactions" and "Logs (Analytics)" to query requests, traces, dependencies, customEvents, customMetrics, exceptions

Example Kusto queries:

```kusto
requests
| where timestamp > ago(30m)
| project timestamp, name, resultCode, duration, success

dependencies
| where timestamp > ago(30m)
| project timestamp, name, target, duration, success

customEvents
| where name == "work_endpoint_invoked"
| project timestamp, name, tostring(customDimensions)

customMetrics
| where name == "work_duration_ms"
| project timestamp, name, value

exceptions
| where timestamp > ago(30m)
| project timestamp, type, problemId, outerMessage
```

---

## 5) Permissions and access

- Ingestion: The SDK pushes telemetry to Application Insights using the connection string; no Azure role assignments are required for ingestion.
- Viewing data: Any user who needs to view telemetry in the portal should have at least the "Monitoring Reader" role on the Application Insights resource (or the containing resource group/subscription).
- Optional (advanced): AAD-authenticated ingestion is supported by newer SDK modes but is not required for this sample.

---

## Configuration options

- `APPLICATIONINSIGHTS_CONNECTION_STRING` (recommended): Set as an app setting in the Web App or environment variable locally. Overrides `appsettings.json`.
- `appsettings.json` fallback: You can paste the connection string under `ApplicationInsights:ConnectionString` for local runs.

---

## Clean up

```powershell
az group delete -n $RG_NAME --yes --no-wait
```

---

## Troubleshooting

- If you see no data in Live Metrics, ensure the connection string is set on the Web App and that the app is receiving traffic.
- Check Web App logs: `az webapp log tail -g $RG_NAME -n $WEBAPP_NAME`
- Verify the runtime: `az webapp show -g $RG_NAME -n $WEBAPP_NAME --query siteConfig.linuxFxVersion -o tsv`

A new repository for sample code for my AZ-204 course
