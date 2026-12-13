using Pos.Api.Data;
using Pos.Api;
using Pos.Api.Models;
using Pos.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);


builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR();
builder.Services.Configure<HardwareSettings>(builder.Configuration.GetSection("Hardware"));
builder.Services.AddSingleton<IPrinterService, PrinterService>();


builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Server=(localdb)\\mssqllocaldb;Database=PosDb;Trusted_Connection=True;TrustServerCertificate=True"));


builder.Services.AddHostedService<Pos.Api.Services.DataSeeder>();



builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend",
        policy =>
        {
            policy.WithOrigins(
                    "http://localhost:5173", 
                    "http://localhost:4200", 
                    "http://127.0.0.1:4200",
                    "https://localhost:4200", 
                    "https://127.0.0.1:4200")
                   .AllowAnyHeader()
                   .AllowAnyMethod()
                   .AllowCredentials();
        });
});

var app = builder.Build();


if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}



if (!string.IsNullOrWhiteSpace(app.Configuration["ASPNETCORE_HTTPS_PORT"]))
{
    app.UseHttpsRedirection();
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("AllowFrontend");
app.UseAuthorization();
app.MapControllers();
app.MapHub<PosHub>("/poshub");
app.MapGet("/health", () => Results.Ok(new { ok = true, service = "Pos.Api", utc = DateTime.UtcNow }));



app.MapGet("/health/live", () => Results.Ok(new { status = "alive", service = "Pos.Api", utc = DateTime.UtcNow }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "ready", service = "Pos.Api", utc = DateTime.UtcNow }));


app.MapFallback("/api/{**path}", (string path) => Results.NotFound(new { error = "not_found", path = "/api/" + path }));
app.MapFallbackToFile("index.html");

app.Run();
