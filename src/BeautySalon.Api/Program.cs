using System.Threading.RateLimiting;
using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Api.Features.Billing;
using BeautySalon.Api.Features.Catalog;
using BeautySalon.Api.Features.Customers;
using BeautySalon.Api.Features.Portal;
using BeautySalon.Api.Features.Reports;
using BeautySalon.Api.Features.Scheduling;
using BeautySalon.Api.Features.Settings;
using BeautySalon.Api.Features.Staff;
using BeautySalon.Infrastructure;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- Services ----------
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services
    .AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();

builder.Services.ConfigureApplicationCookie(options =>
{
    // Backend-for-frontend: the Angular app is served from the same origin and uses this cookie.
    options.Cookie.Name = "salon.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict; // primary CSRF defence for a same-origin SPA
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.SlidingExpiration = true;

    // APIs return status codes instead of redirecting to a login page.
    options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});

builder.Services.AddAuthorization(Policies.Configure);
builder.Services.Configure<ReminderOptions>(builder.Configuration.GetSection(ReminderOptions.SectionName));
builder.Services.AddHostedService<AppointmentReminderService>();

var loginPermitLimit = builder.Configuration.GetValue("RateLimiting:LoginPermitLimit", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.LoginRateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = loginPermitLimit, Window = TimeSpan.FromMinutes(1) }));
    // Public catalog/availability (client portal): generous, but stops scraping and hammering.
    options.AddPolicy(PublicEndpoints.RateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = builder.Configuration.GetValue("RateLimiting:PublicPermitLimit", 120), Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddSingleton<ICalendarNotifier, CalendarNotifier>();

var app = builder.Build();

// ---------- Startup tasks ----------
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<DbInitializer>().InitializeAsync();
}

// ---------- Pipeline ----------
app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

var contentSecurityPolicy = ContentSecurityPolicy.Build(app.Environment.WebRootPath);
app.Use(async (ctx, next) =>
{
    var headers = ctx.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.OnStarting(() =>
    {
        if (ContentSecurityPolicy.AppliesTo(ctx))
        {
            ctx.Response.Headers[ContentSecurityPolicy.HeaderName] = contentSecurityPolicy;
        }

        return Task.CompletedTask;
    });
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles(); // Angular build output (wwwroot) in production
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference(); // http://localhost:5065/scalar
}

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.MapAuthEndpoints();
app.MapAccountEndpoints();
app.MapServiceEndpoints();
app.MapCustomerEndpoints();
app.MapStaffEndpoints();
app.MapTimeOffEndpoints();
app.MapInvitationEndpoints();
app.MapSchedulingEndpoints();
app.MapBillingEndpoints();
app.MapSettingsEndpoints();
app.MapReportEndpoints();
app.MapPublicEndpoints();
app.MapPortalAccountEndpoints();
app.MapPortalBookingEndpoints();
app.MapPortalProfileEndpoints();
app.MapHub<CalendarHub>(CalendarHub.Path);

// Unknown API routes are 404s; everything else is an Angular route.
app.Map("/api/{**path}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));
app.MapFallbackToFile("index.html");

await app.RunAsync();

public partial class Program;
