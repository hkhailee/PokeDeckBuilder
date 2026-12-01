using DeckBuilder.Api.Services;
using DeckBuilder.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddHttpClient<MlClient>(client =>
    client.BaseAddress = new Uri(builder.Configuration["MlService:BaseUrl"]!));

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddCors(o => o.AddPolicy("dev", p =>
    p.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();                    // ← the dividing line

// Postgres may still be starting (or restarting) when the API boots, so retry migrations for a bit
for (var attempt = 1; ; attempt++)
{
    try
    {
        using var scope = app.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
        break;
    }
    catch (Exception ex) when (attempt < 20)
    {
        app.Logger.LogWarning("Database not ready (attempt {Attempt}/20): {Message}", attempt, ex.Message);
        Thread.Sleep(TimeSpan.FromSeconds(3));
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("dev");
app.UseAuthorization();
app.MapControllers();

app.Run();