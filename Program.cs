using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.ApplicationInsights;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// Add Application Insights. Connection string is taken from
// APPLICATIONINSIGHTS_CONNECTION_STRING or appsettings.json
builder.Services.AddApplicationInsightsTelemetry();

// Register HttpClient and a simple service that makes outbound dependency calls
builder.Services.AddHttpClient();
builder.Services.AddSingleton<ExternalService>();

var app = builder.Build();

// Basic root endpoint
app.MapGet("/", (ILoggerFactory loggerFactory) =>
{
    var logger = loggerFactory.CreateLogger("Root");
    logger.LogInformation("Root endpoint invoked");
    return Results.Ok(new
    {
        message = "App Insights demo is running.",
        try = new[] { "/work", "/error" },
        info = "Requests, dependencies, custom events/metrics, and exceptions will appear in Application Insights."
    });
});

// Endpoint that emits custom event/metric and calls an outbound dependency
app.MapGet("/work", async (TelemetryClient telemetryClient, ExternalService externalService, ILoggerFactory loggerFactory) =>
{
    var logger = loggerFactory.CreateLogger("Work");
    var sw = Stopwatch.StartNew();

    telemetryClient.TrackEvent("work_endpoint_invoked", new Dictionary<string, string>
    {
        ["source"] = "demo"
    });

    logger.LogInformation("/work invoked; will call external dependency");

    // Make a simple outbound HTTP call to demonstrate dependency tracking
    var responseText = await externalService.FetchText("https://example.com/");

    sw.Stop();
    telemetryClient.GetMetric("work_duration_ms").TrackValue(sw.Elapsed.TotalMilliseconds);

    return Results.Ok(new
    {
        message = "Work completed",
        bytesReceived = responseText.Length,
        durationMs = sw.Elapsed.TotalMilliseconds
    });
});

// Endpoint that throws an exception
app.MapGet("/error", () =>
{
    throw new InvalidOperationException("Intentional demo exception from /error endpoint");
});

app.Run();

public class ExternalService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ExternalService> _logger;

    public ExternalService(IHttpClientFactory httpClientFactory, ILogger<ExternalService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<string> FetchText(string url)
    {
        var client = _httpClientFactory.CreateClient();
        _logger.LogInformation("Fetching {Url}", url);
        using var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}


