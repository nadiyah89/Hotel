using System.Text.Json.Serialization;
using System.Diagnostics;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.OpenApi;
using SharannOS.Api;
using SharannOS.Application;
using SharannOS.Infrastructure;

var operatorConsole = args.Contains("--operator-console", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(x => x != "--operator-console").ToArray());

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Description = "Short-lived staff access token. Customer authentication is separate."
    });
    options.AddSecurityDefinition("FirebaseCustomer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "Firebase ID token",
        Description = "Firebase Phone Authentication ID token from the configured test project."
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
    options.OperationFilter<StaffSwaggerSecurityFilter>();
    options.DocumentFilter<CustomerSwaggerSecurityDocumentFilter>();
});
var staffTokens = new StaffTokens(builder.Configuration);
builder.Services.AddSingleton(staffTokens);
builder.Services.AddSingleton<InMemoryStaffIdentityStore>();
builder.Services.AddSingleton<IUserStore<StaffIdentityUser>>(sp => sp.GetRequiredService<InMemoryStaffIdentityStore>());
builder.Services.AddIdentityCore<StaffIdentityUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
});
builder.Services.AddSingleton<StaffRefreshSessions>();
builder.Services.AddSingleton<SuperAdminMfaStore>();
builder.Services.AddSingleton<SuperAdminMfaChallenges>();
builder.Services.AddSingleton<SuperAdminProvisioningGate>();
builder.Services.AddSingleton<StaffLoginLocks>();
builder.Services.AddScoped<StaffAuthService>();
builder.Services.AddScoped<SuperAdminMfaService>();
builder.Services.AddScoped<SuperAdminProvisioner>();
builder.Services.AddSingleton<IFirebaseCustomerTokenVerifier, FirebaseAdminCustomerTokenVerifier>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = staffTokens.ValidationParameters();
        options.Events = new JwtBearerEvents { OnTokenValidated = StaffJwtValidation.ValidateAsync };
    })
    .AddScheme<AuthenticationSchemeOptions, FirebaseCustomerAuthenticationHandler>("FirebaseCustomer", _ => { });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("StaffOnly", policy => policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser());
    options.AddPolicy("CustomerOnly", policy => policy.AddAuthenticationSchemes("FirebaseCustomer").RequireAuthenticatedUser());
});
var staffOrigin = builder.Configuration["StaffAuth:AllowedOrigin"];
if (!string.IsNullOrWhiteSpace(staffOrigin))
    builder.Services.AddCors(options => options.AddPolicy("StaffBrowser", policy =>
        policy.WithOrigins(staffOrigin).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddSingleton<InMemoryTenancyStore>();
builder.Services.AddSingleton<ITenancyStore>(sp => sp.GetRequiredService<InMemoryTenancyStore>());
builder.Services.AddSingleton<InMemoryCatalogStore>();
builder.Services.AddSingleton<ICustomerRepository>(services => services.GetRequiredService<InMemoryCatalogStore>());
builder.Services.AddSingleton<IPropertyCatalogRepository>(services => services.GetRequiredService<InMemoryCatalogStore>());
builder.Services.AddSingleton<IInventoryReservationRepository>(services => services.GetRequiredService<InMemoryCatalogStore>());
builder.Services.AddSingleton<IPhysicalRoomAssignmentRepository>(services => services.GetRequiredService<InMemoryCatalogStore>());
builder.Services.AddSingleton<InMemoryBookingStore>();
builder.Services.AddSingleton<IBookingRepository>(services => services.GetRequiredService<InMemoryBookingStore>());
builder.Services.AddSingleton<IStayRepository>(services => services.GetRequiredService<InMemoryBookingStore>());
builder.Services.AddSingleton<IFinanceRepository, InMemoryFinanceStore>();
builder.Services.AddSingleton<IBookingQuoteProvider, UnconfiguredBookingQuote>();
builder.Services.AddSingleton<IBookingHoldPolicy, UnconfiguredBookingHoldPolicy>();
builder.Services.AddSingleton<IAuditSink, LoggingAuditSink>();
builder.Services.AddScoped<StaffScopeAuthorizer>();
builder.Services.AddScoped<StaffPermissionChecker>();
builder.Services.AddScoped<OrganizationManagement>();
builder.Services.AddScoped<StaffMembershipManagement>();
builder.Services.AddScoped<CatalogManagement>();
builder.Services.AddScoped<CustomerProfileManagement>();
builder.Services.AddScoped<BookingManagement>();
builder.Services.AddScoped<FinanceManagement>();

var app = builder.Build();

app.Use(async (http, next) =>
{
    try { await next(); }
    catch (AppException error)
    {
        http.Response.StatusCode = error.Error switch
        {
            AppError.Forbidden => 403,
            AppError.NotFound => 404,
            AppError.Conflict => 409,
            AppError.Unavailable => 503,
            _ => 400
        };
        await http.Response.WriteAsJsonAsync(new { error = error.Message });
    }
    catch (ArgumentException error)
    {
        http.Response.StatusCode = 400;
        await http.Response.WriteAsJsonAsync(new { error = error.Message });
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

    // launchSettings opens Swagger in IDEs; dotnet run does not honor launchBrowser.
    if (OperatingSystem.IsWindows() && app.Configuration.GetValue("Swagger:OpenBrowser", true))
    {
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            try
            {
                var baseUrl = app.Urls.FirstOrDefault(url => url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase))
                    ?? app.Urls.FirstOrDefault(url => url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase));
                if (baseUrl is not null)
                    Process.Start(new ProcessStartInfo($"{baseUrl.TrimEnd('/')}/swagger") { UseShellExecute = true });
            }
            catch (Exception error)
            {
                app.Logger.LogWarning(error, "Could not open the development Swagger browser tab.");
            }
        });
    }
}

if (!string.IsNullOrWhiteSpace(staffOrigin)) app.UseCors("StaffBrowser");
app.UseAuthentication();
app.UseAuthorization();
app.Use(EndpointPermissions.EnforceAsync);
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "SharannOS.V1.Api" }))
    .AllowAnonymous().WithTags("Health");
app.MapTenancyEndpoints();
app.MapCatalogEndpoints();
app.MapBookingEndpoints();
app.MapFinanceEndpoints();
app.MapStaffAuthEndpoints();
app.MapCustomerSessionEndpoints();
EndpointPermissions.ValidateCoverage(app);

if (operatorConsole) SuperAdminOperatorConsole.Start(app);
app.Run();

public partial class Program { }
