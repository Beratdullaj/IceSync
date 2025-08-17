using IceSync.Client;
using IceSync.Data;
using IceSync.Interfaces;
using IceSync.Options;
using IceSync.Services;
using Microsoft.EntityFrameworkCore;
using System;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<UniversalLoaderOptions>(
    builder.Configuration.GetSection("UniversalLoader"));

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IUniversalLoaderClient, UniversalLoaderClient>();
builder.Services.AddSingleton<WorkflowSyncService>();
builder.Services.AddSingleton<IWorkflowSyncService>(sp => sp.GetRequiredService<WorkflowSyncService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<WorkflowSyncService>());

builder.Services.AddControllersWithViews()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Workflows}/{action=Index}/{id?}");

app.Run();
