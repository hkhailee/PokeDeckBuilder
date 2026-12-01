using DeckBuilder.Api.Data;
using DeckBuilder.Worker.Jobs;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddHttpClient("pokemontcg", client =>
{
    client.BaseAddress = new Uri("https://api.pokemontcg.io/v2/");
    var key = builder.Configuration["PokemonTcgApi:ApiKey"];
    if (!string.IsNullOrEmpty(key))
        client.DefaultRequestHeaders.Add("X-Api-Key", key);
    client.Timeout = TimeSpan.FromSeconds(60);
});

builder.Services.AddHttpClient("limitless", client =>
{
    client.BaseAddress = new Uri("https://play.limitlesstcg.com/api/");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PokeDeckBuilder/0.1 (dev)");
    client.Timeout = TimeSpan.FromSeconds(60);
});
/* GETS TOURNOMENT DECK DATA FROM LIMITLESS TCG */
builder.Services.AddHostedService<DecklistSyncJob>();

builder.Services.AddHostedService<CardSyncJob>();

var host = builder.Build();
host.Run();