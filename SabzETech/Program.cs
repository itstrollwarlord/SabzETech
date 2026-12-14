using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Read Connection String
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// 2. Register DbContext with Transient Retry Resiliency
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorNumbersToAdd: null);
        sqlOptions.CommandTimeout(30);
    }));

// 3. Register Custom Scoped Services
builder.Services.AddScoped<IRiskEvaluationService, RiskEvaluationService>();
builder.Services.AddScoped<IAlertService, AlertService>();
builder.Services.AddHttpClient<IImageAnalysisService, ImageAnalysisService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

// 4. Add Controllers
builder.Services.AddControllers();

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactApp", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// 5. Register Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Seed baseline defaults if database is empty
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (db.Database.IsRelational())
        {
            DbInitializer.Seed(db);
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database seeding failed during startup. Verify SQL Server is running and check DefaultConnection.");
    }
}

// 6. Configure Swagger Middleware
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "AgriIoT API v1");
        c.RoutePrefix = "swagger";
    });
}

// Disabled during local HTTP development for hardware compatibility
// app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseCors("ReactApp");

app.UseAuthorization();
app.MapControllers();

app.Run();