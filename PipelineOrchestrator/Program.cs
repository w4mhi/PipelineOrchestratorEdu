using System;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Components;
using PipelineOrchestrator.Services;
using PipelineOrchestrator.Workers;
using PipelineOrchestrator.Hubs;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Configuration
builder.Services.Configure<PipelineConfig>(builder.Configuration.GetSection("Pipeline"));

// Load and validate configuration
PipelineConfig config = builder.Configuration.GetSection("Pipeline").Get<PipelineConfig>() 
    ?? throw new InvalidOperationException("Pipeline configuration not found in appsettings.json");

// Validate stage configuration (2-10 stages required)
try
{
    config.Validate();
}
catch (InvalidOperationException ex)
{
    Console.WriteLine($"❌ CONFIGURATION ERROR: {ex.Message}");
    throw;
}

// Register core services - orchestrator as singleton and hosted service
ServiceDescriptor orchestratorDescriptor = new ServiceDescriptor(
    typeof(PipelineOrchestratorService),
    typeof(PipelineOrchestratorService),
    ServiceLifetime.Singleton);
builder.Services.Add(orchestratorDescriptor);
builder.Services.AddSingleton<IPipelineOrchestrator>(sp => sp.GetRequiredService<PipelineOrchestratorService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<PipelineOrchestratorService>());

// Register other core services
builder.Services.AddSingleton<IMetricsCollector, MetricsCollectorService>();

// Register health monitor as singleton and hosted service
ServiceDescriptor healthMonitorDescriptor = new ServiceDescriptor(
    typeof(HealthMonitorService),
    typeof(HealthMonitorService),
    ServiceLifetime.Singleton);
builder.Services.Add(healthMonitorDescriptor);
builder.Services.AddSingleton<IHealthMonitor>(sp => sp.GetRequiredService<HealthMonitorService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<HealthMonitorService>());

// Register broadcast service
builder.Services.AddHostedService<BroadcastService>();

// Register workers with factory pattern
Console.WriteLine($"=== Worker Configuration ===");
Console.WriteLine($"Total Stages: {config.Stages.Count}");

foreach (StageConfig stage in config.Stages)
{
    StageType stageType = stage.GetStageType();
    Console.WriteLine(
        $"Stage {stage.StageNumber} ({stage.StageName}): " +
        $"{stage.TotalWorkerCount} workers (Type: {stageType})");
}

Console.WriteLine($"===========================");

// Dynamically register workers for all stages
foreach (StageConfig stageConfig in config.Stages)
{
    StageId stageId = (StageId)stageConfig.StageNumber;
    
    // Register fast workers
    for (int i = 0; i < stageConfig.FastWorkerCount; i++)
    {
        int minDelay = stageConfig.StageNumber == 1 
            ? stageConfig.TaskGenerationMinDelayMs 
            : stageConfig.FastWorkerDelayMs;
        int maxDelay = stageConfig.StageNumber == 1 
            ? stageConfig.TaskGenerationMaxDelayMs 
            : stageConfig.FastWorkerDelayMs + 1;
        
        // Use GUID suffix to guarantee uniqueness while keeping readable prefix
        string guidSuffix = Guid.NewGuid().ToString("N")[..6];
        string workerName = stageConfig.SlowWorkerCount > 0 
            ? $"S{stageConfig.StageNumber}-{stageConfig.StageName}-Fast-{guidSuffix}" 
            : $"S{stageConfig.StageNumber}-{stageConfig.StageName}-{guidSuffix}";
        
        builder.Services.AddSingleton<IHostedService>(sp => WorkerFactory.CreateWorker(
            stageId,
            workerName,
            WorkerCapability.Fast,
            minDelay,
            maxDelay,
            sp.GetRequiredService<IPipelineOrchestrator>(),
            sp.GetRequiredService<IHealthMonitor>(),
            sp.GetRequiredService<IMetricsCollector>(),
            config,
            stageConfig.ActionName,
            sp.GetRequiredService<ILogger<GenericWorker>>()
        ));
    }
    
    // Register slow workers
    for (int i = 0; i < stageConfig.SlowWorkerCount; i++)
    {
        // Use GUID suffix to guarantee uniqueness while keeping readable prefix
        string guidSuffix = Guid.NewGuid().ToString("N")[..6];
        builder.Services.AddSingleton<IHostedService>(sp => WorkerFactory.CreateWorker(
            stageId,
            $"S{stageConfig.StageNumber}-{stageConfig.StageName}-Slow-{guidSuffix}",
            WorkerCapability.Slow,
            stageConfig.SlowWorkerMinDelayMs,
            stageConfig.SlowWorkerMaxDelayMs,
            sp.GetRequiredService<IPipelineOrchestrator>(),
            sp.GetRequiredService<IHealthMonitor>(),
            sp.GetRequiredService<IMetricsCollector>(),
            config,
            stageConfig.ActionName,
            sp.GetRequiredService<ILogger<GenericWorker>>()
        ));
    }
}

// Add services
// Enums travel as names ("High", "Running") in requests and responses, as the API contract documents.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(
    options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// CORS for development - read from configuration
CorsConfig corsConfig = builder.Configuration.GetSection("Cors").Get<CorsConfig>() ?? new CorsConfig();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(corsConfig.AllowedOrigins.ToArray())
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

WebApplication app = builder.Build();

// Configure HTTP pipeline
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseStaticFiles();
app.UseRouting();
app.UseCors();
app.UseAntiforgery();

app.MapControllers();
app.MapHub<PipelineHub>("/pipelineHub");
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// OpenAPI document at /openapi/v1.json, browsed with Scalar at /scalar/v1
app.MapOpenApi();
app.MapScalarApiReference();

app.Run();

