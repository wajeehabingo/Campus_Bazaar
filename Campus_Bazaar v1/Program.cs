using System.Net;
using System.Text.Json;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Register EF Core Database Context
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// Register Application Services
builder.Services.AddSingleton<JwtTokenService>();
<<<<<<< HEAD
var pythonBaseUrl = builder.Configuration["PythonAnalytics:BaseUrl"] ?? "http://localhost:8000";

builder.Services.AddHttpClient<Campus_Bazaar_v1.Services.PythonAnalyticsService>(client =>
{
    client.BaseAddress = new Uri(pythonBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});

// Register Controllers and MVC Views
builder.Services.AddControllersWithViews();
=======

// Register Controllers
builder.Services.AddControllers();
>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f

// Configure CORS for Frontend (http://localhost:5500)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if (allowedOrigins == null || allowedOrigins.Length == 0)
{
    allowedOrigins = new[] { "http://localhost:5500" };
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCorsPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// Global Exception Handling Middleware
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "application/json";

        var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
        var errorMessage = "An unexpected internal server error occurred.";

        List<string> errors = new();
        if (exceptionFeature != null && app.Environment.IsDevelopment())
        {
            errors.Add(exceptionFeature.Error.Message);
        }

        var response = ApiResponse<object>.FailureResult(errorMessage, errors);
        var jsonResponse = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(jsonResponse);
    });
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

app.UseRouting();

// Must be placed after UseRouting and before UseAuthorization
app.UseCors("FrontendCorsPolicy");

// Parse & validate Bearer JWT token onto HttpContext.User when provided
app.Use(async (context, next) =>
{
    var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(authHeader) &&
        authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        var token = authHeader["Bearer ".Length..].Trim();
        var jwtService = context.RequestServices.GetService<JwtTokenService>();
        if (jwtService != null)
        {
            var principal = jwtService.ValidateToken(token);
            if (principal != null)
            {
                context.User = principal;
            }
        }
    }

    await next();
});

app.UseAuthorization();

app.MapControllers();
<<<<<<< HEAD

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
=======
>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f

app.Run();