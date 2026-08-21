using System;
using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using CamMonitor.Core.Data;
using CamMonitor.Core.Services;
using CamMonitor.Web.Hubs;
using Microsoft.AspNetCore.SignalR;
using CamMonitor.Core.Models;

var builder = WebApplication.CreateBuilder(args);

// Configure default URL to http://localhost:5000 if not specified
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) && !args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase)))
{
    builder.WebHost.UseUrls("http://localhost:5000");
}

// Add Services
builder.Services.AddControllers();
builder.Services.AddSignalR();

// Database
string dbPath = Path.Combine(builder.Environment.ContentRootPath, "cammonitor.db");
builder.Services.AddDbContext<CamDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

// Core Services
builder.Services.AddSingleton<StreamManager>();
builder.Services.AddSingleton<SystemMonitorService>();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

// Ensure DB Created & Seeded
using (var initScope = app.Services.CreateScope())
{
    var db = initScope.ServiceProvider.GetRequiredService<CamDbContext>();
    db.Database.EnsureCreated();

    var streamManager = initScope.ServiceProvider.GetRequiredService<StreamManager>();
    var scopeFactory = initScope.ServiceProvider.GetRequiredService<IServiceScopeFactory>();

    // Wire alert broadcaster from StreamManager to SignalR & DB safely using ScopeFactory
    streamManager.OnDetectionAlert += async (sender, alertEvent) =>
    {
        try
        {
            using var alertScope = scopeFactory.CreateScope();
            var alertDb = alertScope.ServiceProvider.GetRequiredService<CamDbContext>();
            var hubContext = alertScope.ServiceProvider.GetRequiredService<IHubContext<CameraHub>>();

            alertDb.DetectionEvents.Add(alertEvent);
            await alertDb.SaveChangesAsync();

            await hubContext.Clients.All.SendAsync("ReceiveAlertEvent", alertEvent);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AlertLogger Error]: {ex.Message}");
        }
    };

    // Auto-start active camera streams
    var cameras = db.Cameras.Where(c => c.IsEnabled).ToList();
    var aiConfigs = db.AiConfigs.ToList();

    foreach (var cam in cameras)
    {
        var ai = aiConfigs.FirstOrDefault(a => a.CameraId == cam.Id);
        streamManager.StartCameraStream(cam, ai);
    }
}

app.UseCors("AllowAll");
app.UseStaticFiles();
app.UseRouting();

app.MapControllers();
app.MapHub<CameraHub>("/hubs/camera");

// Default Fallback to Index.html for Single Page App
app.MapFallbackToFile("index.html");

app.Run();
