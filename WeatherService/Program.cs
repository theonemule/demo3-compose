using StackExchange.Redis;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Connect to Redis — 'cache' is the service name in docker-compose.yml,
// which Docker Compose automatically makes available as a hostname.
var redisConn = builder.Configuration["Redis:ConnectionString"]
    ?? throw new InvalidOperationException("Missing Redis:ConnectionString");

builder.Services.AddSingleton<IConnectionMultiplexer>(
    ConnectionMultiplexer.Connect(redisConn));

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild",
    "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

const string CacheKey = "weatherforecast";
const int TtlSeconds  = 30;

// GET — return cached forecasts, or generate and cache new ones
app.MapGet("/weatherforecast", async (IConnectionMultiplexer redis) =>
{
    var db = redis.GetDatabase();
    var cached = await db.StringGetAsync(CacheKey);

    if (cached.HasValue)
    {
        var ttl = await db.KeyTimeToLiveAsync(CacheKey);
        Console.WriteLine($"[cache HIT] {ttl?.TotalSeconds:F0}s remaining");
        return Results.Ok(JsonSerializer.Deserialize<WeatherForecast[]>(cached!));
    }

    var forecasts = Enumerable.Range(1, 5).Select(i => new WeatherForecast(
        DateOnly.FromDateTime(DateTime.Now.AddDays(i)),
        Random.Shared.Next(-20, 55),
        summaries[Random.Shared.Next(summaries.Length)]
    )).ToArray();

    await db.StringSetAsync(
        CacheKey,
        JsonSerializer.Serialize(forecasts),
        TimeSpan.FromSeconds(TtlSeconds));

    Console.WriteLine($"[cache MISS] Generated fresh forecasts, cached for {TtlSeconds}s");
    return Results.Ok(forecasts);
})
.WithName("GetWeatherForecast")
.WithOpenApi();

// DELETE — bust the cache so the next GET generates fresh data
app.MapDelete("/weatherforecast/cache", async (IConnectionMultiplexer redis) =>
{
    await redis.GetDatabase().KeyDeleteAsync(CacheKey);
    Console.WriteLine("[cache BUST] Key deleted");
    return Results.Ok(new { message = "Cache cleared — next GET will generate fresh forecasts." });
})
.WithName("ClearCache")
.WithOpenApi();

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

