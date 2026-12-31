using Pariksha.Api.Auditing;
using Pariksha.Api.Authorization;
using Pariksha.Api.Http;
using Pariksha.Api.Middleware;
using Pariksha.Api.Realtime;
using Pariksha.Api.RateLimiting;
using Pariksha.Application;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Infrastructure;
using Serilog;

const string CorsPolicy = "CrmUi";

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantContext>(provider => provider.GetRequiredService<TenantContext>());

// Staff actions are written into the audit log by one filter for every controller, so no controller has to remember to do it.
builder.Services.AddScoped<AuditResultFilter>();

builder.Services
    .AddControllers(options => options.Filters.AddService<AuditResultFilter>())
    .ConfigureApiBehaviorOptions(options =>
    {
        // Bad JSON and missing fields get the same error body as every other failure.
        options.InvalidModelStateResponseFactory = context =>
        {
            var error = ApiErrors.FromModelState(context.ModelState);
            return new Microsoft.AspNetCore.Mvc.ObjectResult(ApiErrors.From(error, context.HttpContext.TraceIdentifier))
            {
                StatusCode = ApiErrors.StatusCode(error.Type),
            };
        };
    });

builder.Services.AddOpenApi();
builder.Services.AddPariskhaAuthentication();
builder.Services.AddPermissionPolicies();
builder.Services.AddPariskhaRateLimiting();
builder.Services.AddResultsRealtime(builder.Configuration);

// Only the React app's origin may call the API from a browser. Set it per environment with
// Cors__AllowedOrigins__0, Cors__AllowedOrigins__1 and so on. An empty list allows nobody.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    // The live-leaderboard connection (SignalR) is made with credentials. Allowed for the listed origins only.
    .AllowCredentials()
    .WithExposedHeaders("Content-Disposition")));

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();
app.UsePaperPictures();
app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseMiddleware<PlatformContextMiddleware>();
app.UseMiddleware<AccountCheckMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ResultsHub>(ResultsHub.Route);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Pariksha API v1");
        options.RoutePrefix = "swagger";
    });

    // A shortcut for trying the API without a real Google account. The route does not exist unless
    // the environment is Development AND Auth:EnableDevLogin is true.
    if (app.Configuration.GetValue<bool>("Auth:EnableDevLogin"))
    {
        app.Logger.LogWarning("Development login is ON: POST /api/v1/auth/dev-login signs anyone in by email. Never enable this outside your own PC.");

        app.MapPost("/api/v1/auth/dev-login", async (DevLoginRequest request, IAuthService auth, HttpContext http, CancellationToken cancellationToken) =>
            {
                var result = await auth.SignInForDevelopmentAsync(request.Email, http.GetClientInfo(), cancellationToken);
                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : Results.Json(ApiErrors.From(result.Error, http.TraceIdentifier), statusCode: ApiErrors.StatusCode(result.Error.Type));
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth);
    }
}

app.Run();

/// <summary>POST /api/v1/auth/dev-login. Development only.</summary>
internal sealed record DevLoginRequest(string Email);

/// <summary>Lets integration tests start the API in memory.</summary>
public partial class Program;
