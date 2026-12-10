using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using SharannOS.Application;

namespace SharannOS.Api;

public sealed record StaffLoginRequest(string Email, string Password);
public sealed record MfaChallengeRequest(string ChallengeToken);
public sealed record MfaCodeRequest(string ChallengeToken, string Code);
public sealed record MfaRecoveryRequest(string ChallengeToken, string RecoveryCode);
public sealed record MfaRecoveryRotationRequest(string Code);
public sealed record StaffMfaCompletionResponse(StaffTokenResult Session, IReadOnlyList<string>? RecoveryCodes);

public static class StaffAuthEndpoints
{
    private const string RefreshCookie = "sharannos_staff_refresh";
    private const string CsrfCookie = "sharannos_staff_csrf";
    private const string CookiePath = "/api/v1/staff-auth";

    public static void MapStaffAuthEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup(CookiePath).WithTags("Staff authentication");
        auth.MapPost("/login", async (StaffLoginRequest input, HttpContext http,
            StaffAuthService service, IConfiguration config, CancellationToken ct) =>
        {
            RequireBrowserOrigin(http, config);
            var result = await service.LoginAsync(input.Email, input.Password, ct);
            http.Response.Headers.CacheControl = "no-store";
            if (result.Challenge is not null) return Results.Accepted(value: result.Challenge);
            SetCookies(http, result.Session!);
            return Results.Ok(result.Session!.Token);
        }).AllowAnonymous().WithName("StaffLogin").Produces<StaffTokenResult>()
          .Produces<StaffMfaChallenge>(StatusCodes.Status202Accepted)
          .WithSummary("Staff credentials only; no registration or role selection");
        auth.MapPost("/mfa/enrollment", async (MfaChallengeRequest input, HttpContext http,
            SuperAdminMfaService service, IConfiguration config, CancellationToken ct) =>
        {
            RequireBrowserOrigin(http, config);
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await service.BeginEnrollmentAsync(input.ChallengeToken, ct));
        }).AllowAnonymous().WithName("BeginSuperAdminMfaEnrollment").Produces<MfaEnrollment>()
          .WithSummary("Password challenge required; authenticator secret is returned once to the enrolling operator");
        auth.MapPost("/mfa/enrollment/confirm", async (MfaCodeRequest input, HttpContext http,
            SuperAdminMfaService service, IConfiguration config, CancellationToken ct) =>
        {
            RequireBrowserOrigin(http, config);
            var result = await service.ConfirmEnrollmentAsync(input.ChallengeToken, input.Code, ct);
            SetCookies(http, result.Session);
            return Results.Ok(new StaffMfaCompletionResponse(result.Session.Token, result.RecoveryCodes));
        }).AllowAnonymous().WithName("ConfirmSuperAdminMfaEnrollment")
          .Produces<StaffMfaCompletionResponse>()
          .WithSummary("Verify TOTP before issuing a session; recovery codes are shown once");
        auth.MapPost("/mfa/verify", async (MfaCodeRequest input, HttpContext http,
            SuperAdminMfaService service, IConfiguration config, CancellationToken ct) =>
        {
            RequireBrowserOrigin(http, config);
            var result = await service.VerifyAsync(input.ChallengeToken, input.Code, false, ct);
            SetCookies(http, result.Session);
            return Results.Ok(result.Session.Token);
        }).AllowAnonymous().WithName("VerifySuperAdminTotp").Produces<StaffTokenResult>();
        auth.MapPost("/mfa/recovery", async (MfaRecoveryRequest input, HttpContext http,
            SuperAdminMfaService service, IConfiguration config, CancellationToken ct) =>
        {
            RequireBrowserOrigin(http, config);
            var result = await service.VerifyAsync(input.ChallengeToken, input.RecoveryCode, true, ct);
            SetCookies(http, result.Session);
            return Results.Ok(result.Session.Token);
        }).AllowAnonymous().WithName("UseSuperAdminRecoveryCode").Produces<StaffTokenResult>()
          .WithSummary("Single-use recovery code; the code is stored only as a hash");
        auth.MapPost("/mfa/recovery-codes/rotate", async (MfaRecoveryRotationRequest input,
            HttpContext http, SuperAdminMfaService service, IConfiguration config, CancellationToken ct) =>
        {
            RequireBrowserOrigin(http, config);
            RequireCsrf(http);
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await service.RotateRecoveryCodesAsync(ActorId(http), input.Code, ct));
        }).RequireAuthorization("StaffOnly").WithName("RotateSuperAdminRecoveryCodes")
          .Produces<RecoveryCodeRotation>();
        auth.MapPost("/refresh", async (HttpContext http, StaffAuthService service,
            IConfiguration config, CancellationToken ct) =>
        {
            RequireBrowserOrigin(http, config);
            var csrf = RequireCsrf(http);
            var refresh = http.Request.Cookies[RefreshCookie] ?? "";
            try
            {
                var result = await service.RefreshAsync(refresh, csrf, ct);
                SetCookies(http, result);
                return Results.Ok(result.Token);
            }
            catch (AppException error) when (error.Error == AppError.Forbidden)
            {
                ClearCookies(http);
                return Results.Unauthorized();
            }
        }).AllowAnonymous().WithName("StaffRefresh").Produces<StaffTokenResult>()
          .WithSummary("Rotates HttpOnly refresh cookie; requires matching CSRF cookie and header");
        auth.MapPost("/logout", (HttpContext http, StaffAuthService service, IConfiguration config) =>
        {
            RequireBrowserOrigin(http, config);
            var csrf = RequireCsrf(http);
            service.Logout(http.Request.Cookies[RefreshCookie] ?? "", csrf);
            ClearCookies(http);
            return Results.NoContent();
        }).AllowAnonymous().WithName("StaffLogout").Produces(StatusCodes.Status204NoContent);
        auth.MapPost("/logout-all", (HttpContext http, StaffAuthService service, IConfiguration config) =>
        {
            RequireBrowserOrigin(http, config);
            RequireCsrf(http);
            service.LogoutAll(ActorId(http));
            ClearCookies(http);
            return Results.NoContent();
        }).RequireAuthorization("StaffOnly").WithName("StaffLogoutAll")
          .Produces(StatusCodes.Status204NoContent);
        auth.MapGet("/me", async (HttpContext http, StaffAuthService service, CancellationToken ct) =>
            Results.Ok(await service.ProfileAsync(ActorId(http), ct)))
            .RequireAuthorization("StaffOnly").WithName("GetStaffProfile")
            .Produces<StaffProfile>();
    }

    private static Guid ActorId(HttpContext http) =>
        Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id : throw new AppException(AppError.Forbidden, "Staff identity required.");
    private static void RequireBrowserOrigin(HttpContext http, IConfiguration config)
    {
        if (string.Equals(http.Request.Headers["Sec-Fetch-Site"], "cross-site", StringComparison.OrdinalIgnoreCase))
            throw new AppException(AppError.Forbidden, "Cross-site staff session request denied.");
        var origin = http.Request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin)) return;
        var allowed = config["StaffAuth:AllowedOrigin"];
        var expected = !string.IsNullOrWhiteSpace(allowed) ? allowed.TrimEnd('/') :
            $"{http.Request.Scheme}://{http.Request.Host}";
        if (!string.Equals(origin.TrimEnd('/'), expected, StringComparison.OrdinalIgnoreCase))
            throw new AppException(AppError.Forbidden, "Staff session origin denied.");
    }
    private static string RequireCsrf(HttpContext http)
    {
        var cookie = http.Request.Cookies[CsrfCookie];
        var header = http.Request.Headers["X-CSRF-Token"].ToString();
        if (string.IsNullOrWhiteSpace(cookie) || string.IsNullOrWhiteSpace(header) ||
            cookie.Length != header.Length || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(cookie), Encoding.UTF8.GetBytes(header)))
            throw new AppException(AppError.Forbidden, "Staff session CSRF check failed.");
        return header;
    }
    private static void SetCookies(HttpContext http, StaffLoginResult result)
    {
        var common = new CookieOptions { Secure = true, SameSite = SameSiteMode.Strict,
            Path = CookiePath, Expires = DateTimeOffset.UtcNow.AddDays(7), IsEssential = true };
        http.Response.Cookies.Append(RefreshCookie, result.RefreshSecret,
            new CookieOptions { Secure = common.Secure, SameSite = common.SameSite,
                Path = common.Path, Expires = common.Expires, IsEssential = true, HttpOnly = true });
        http.Response.Cookies.Append(CsrfCookie, result.CsrfSecret,
            new CookieOptions { Secure = common.Secure, SameSite = common.SameSite,
                Path = common.Path, Expires = common.Expires, IsEssential = true, HttpOnly = false });
        http.Response.Headers.CacheControl = "no-store";
    }
    private static void ClearCookies(HttpContext http)
    {
        http.Response.Cookies.Delete(RefreshCookie, new CookieOptions { Path = CookiePath,
            Secure = true, SameSite = SameSiteMode.Strict });
        http.Response.Cookies.Delete(CsrfCookie, new CookieOptions { Path = CookiePath,
            Secure = true, SameSite = SameSiteMode.Strict });
        http.Response.Headers.CacheControl = "no-store";
    }
}
