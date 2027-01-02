using Npgsql;
using Dotnet10DapperReferenceService;
using Dotnet.Events;

var builder = WebApplication.CreateBuilder(args);

// Build connection string from configuration (supports environment variable overrides)
var postgresHost = builder.Configuration.GetValue<string>("Postgres:Host") ?? "localhost";
var postgresPort = builder.Configuration.GetValue<int>("Postgres:Port", 5432);
var postgresDb = builder.Configuration.GetValue<string>("Postgres:Database") ?? "dotnet10dapper_db";
var postgresUser = builder.Configuration.GetValue<string>("Postgres:Username") ?? "admin";
var postgresPassword = builder.Configuration.GetValue<string>("Postgres:Password") ?? "admin";

var connectionString = $"Host={postgresHost};Port={postgresPort};Database={postgresDb};Username={postgresUser};Password={postgresPassword}";

// Configure database: one pooled data source, read and written with Dapper
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddScoped<InstrumentStatusRepository>();

// Add RabbitMQ background service
builder.Services.AddHostedService<RabbitMqService>();

var app = builder.Build();

// Ensure database is created
using (var scope = app.Services.CreateScope())
{
    var repository = scope.ServiceProvider.GetRequiredService<InstrumentStatusRepository>();
    await repository.EnsureCreatedAsync();
}

// KPI endpoint
app.MapGet("/kpi", async (InstrumentStatusRepository repository) =>
{
    var status = await repository.GetLatestAsync();
    return status != null ? Results.Ok(status) : Results.NotFound();
}).WithName("GetLatestInstrumentStatus");

// Write endpoint: stores one instrument.status.changed event and answers its id
app.MapPost("/instrument-status", async (InstrumentStatusChangedEvent statusChangedEvent, InstrumentStatusRepository repository, ILogger<Program> logger) =>
{
    var deviceId = statusChangedEvent.GetDeviceId();
    var previousStatus = statusChangedEvent.GetPreviousStatus();
    var currentStatus = statusChangedEvent.GetCurrentStatus();
    if (string.IsNullOrEmpty(deviceId) || string.IsNullOrEmpty(previousStatus) || string.IsNullOrEmpty(currentStatus))
    {
        return Results.BadRequest();
    }

    var instrumentStatus = new InstrumentStatus
    {
        DeviceId = deviceId,
        PreviousStatus = previousStatus,
        CurrentStatus = currentStatus,
        Timestamp = DateTime.UtcNow
    };

    var id = await repository.AddAsync(instrumentStatus);

    logger.LogInformation("Saved instrument status to database with ID: {Id}", id);

    return Results.Json(new { id }, statusCode: StatusCodes.Status201Created);
}).WithName("StoreInstrumentStatus");

app.Run();
