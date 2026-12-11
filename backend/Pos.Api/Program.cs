using Pos.Api.Data;
using Pos.Api;
using Pos.Api.Models;
using Pos.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR();
builder.Services.Configure<HardwareSettings>(builder.Configuration.GetSection("Hardware"));
builder.Services.AddSingleton<IPrinterService, PrinterService>();

// Microsoft SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Server=(localdb)\\mssqllocaldb;Database=PosDb;Trusted_Connection=True;TrustServerCertificate=True"));

// Hosted Services
builder.Services.AddHostedService<Pos.Api.Services.DataSeeder>();


// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend",
        policy =>
        {
            policy.WithOrigins(
                    "http://localhost:5173", // legacy React dev
                    "http://localhost:4200", // Angular dev
                    "http://127.0.0.1:4200")
                   .AllowAnyHeader()
                   .AllowAnyMethod()
                   .AllowCredentials();
        });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("AllowFrontend");
app.UseAuthorization();
app.MapControllers();
app.MapHub<PosHub>("/poshub");
app.MapGet("/health", () => Results.Ok(new { ok = true, service = "Pos.Api", utc = DateTime.UtcNow }));

// Unknown /api routes must return JSON 404, never the Angular index.html.
app.MapFallback("/api/{**path}", (string path) => Results.NotFound(new { error = "not_found", path = "/api/" + path }));
app.MapFallbackToFile("index.html");

app.Run();
