using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Services;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
if (args.Contains("--provision-admin", StringComparer.OrdinalIgnoreCase))
{
    Environment.ExitCode = await AdminProvisioningCommand.RunAsync(builder.Configuration);
    return;
}
if (args.Contains("--update-admin-credentials", StringComparer.OrdinalIgnoreCase))
{
    Environment.ExitCode = await AdminProvisioningCommand.UpdateCredentialsAsync(builder.Configuration);
    return;
}

var jwtKey = builder.Configuration["Jwt:Key"];
if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException("Jwt:Key must be configured outside Development using a secure environment variable such as Jwt__Key.");
}
if (!string.IsNullOrWhiteSpace(jwtKey) && System.Text.Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException("Jwt:Key must contain at least 32 bytes.");
}

// Register EF Core Database Context
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// Register Application & DSA Services
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<ResourceRepository>();
builder.Services.AddSingleton<Trie>();
builder.Services.AddSingleton<ResourceDiscoveryService>();
builder.Services.AddSingleton<ActivityTracker>(_ => new ActivityTracker(maxRecentViews: 5));

// Register Bearer JWT Authentication Handler using JwtTokenService
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "Bearer";
        options.DefaultChallengeScheme = "Bearer";
    })
    .AddScheme<AuthenticationSchemeOptions, JwtBearerTokenHandler>("Bearer", _ => { });

builder.Services.AddAuthorization();

builder.Services.AddHttpClient<PythonAnalyticsService>(client =>
{
    var baseUrl = builder.Configuration["PythonAnalytics:BaseUrl"] ?? "http://localhost:8000";
    client.BaseAddress = new Uri(baseUrl.EndsWith("/") ? baseUrl : baseUrl + "/");
    client.Timeout = TimeSpan.FromSeconds(15);
});

// Register Controllers, MVC Views & API Explorer
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();

// Configure CORS for Separate Student (5500) and Admin (5501) Portals
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if (allowedOrigins == null || allowedOrigins.Length == 0)
{
    allowedOrigins = new[]
    {
        "http://localhost:5500",
        "http://127.0.0.1:5500",
        "http://localhost:5501",
        "http://127.0.0.1:5501",
        "http://localhost:5173",
        "http://localhost:3000"
    };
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

// The production reverse proxy (Nginx) terminates HTTPS and forwards the original scheme.
// The API is kept on the private Docker network, behind that proxy.
if (!app.Environment.IsDevelopment())
{
    var forwardedHeaders = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost
    };
    forwardedHeaders.KnownNetworks.Clear();
    forwardedHeaders.KnownProxies.Clear();
    app.UseForwardedHeaders(forwardedHeaders);
}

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
    if (builder.Configuration.GetValue<bool>("Security:EnableHttpsRedirection", true))
        app.UseHttpsRedirection();
}
app.UseDefaultFiles();
app.UseStaticFiles();


app.UseRouting();

// Must be placed after UseRouting and before UseAuthentication / UseAuthorization
app.UseCors("FrontendCorsPolicy");

app.UseAuthentication();
app.Use(async (context, next) =>
{
    var endpoint = context.GetEndpoint();
    if (context.User.Identity?.IsAuthenticated != true ||
        endpoint?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null)
    {
        await next();
        return;
    }

    var rawUserId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? context.User.FindFirstValue("userId")
        ?? context.User.FindFirstValue("sub");
    if (!int.TryParse(rawUserId, out var userId) || userId <= 0)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { success = false, message = "A valid account is required." });
        return;
    }

    try
    {
        var db = context.RequestServices.GetRequiredService<ApplicationDbContext>();
        var accountStatus = await db.Users.AsNoTracking()
            .Where(user => user.UserId == userId)
            .Select(user => user.AccountStatus)
            .SingleOrDefaultAsync(context.RequestAborted);

        if (!string.Equals(accountStatus, "Active", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { success = false, message = "This account is inactive. Please contact an administrator." });
            return;
        }
    }
    catch (Microsoft.Data.SqlClient.SqlException ex)
    {
        app.Logger.LogError(ex, "Could not verify the authenticated account status.");
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(new { success = false, message = "Account status could not be verified because the database is unavailable." });
        return;
    }

    await next();
});
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public sealed class JwtBearerTokenHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly JwtTokenService _jwtTokenService;

    public JwtBearerTokenHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        JwtTokenService jwtTokenService)
        : base(options, logger, encoder)
    {
        _jwtTokenService = jwtTokenService;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authHeader = Request.Headers.Authorization.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(authHeader) ||
            !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var token = authHeader["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            return Task.FromResult(AuthenticateResult.Fail("Missing bearer token."));
        }

        var principal = _jwtTokenService.ValidateToken(token);
        if (principal == null)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid or expired token."));
        }

        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
