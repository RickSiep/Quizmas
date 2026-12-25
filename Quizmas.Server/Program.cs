using Quizmas.Server.Hubs;
using Quizmas.Server.Services;
using Quizmas.Shared;

var builder = WebApplication.CreateBuilder(args);

// Render (and similar hosts) tell the app which port to listen on.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// Origins of the hosted client, e.g. AllowedOrigins__0=https://quizmas.onrender.com
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddSignalR();
builder.Services.AddSingleton<LobbyService>();
builder.Services.AddSingleton(new QuestionService(Path.Combine(builder.Environment.ContentRootPath, "Data", "questions.json")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<GameService>();
builder.Services.AddHostedService<GameTimer>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseCors();
app.MapGet("/", () => "Quizmas server is running.");
app.MapHub<GameHub>(GameHubContract.Path);

app.Run();

public partial class Program;
