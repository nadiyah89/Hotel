using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using SharannOS.Application;
using SharannOS.Infrastructure;

namespace SharannOS.Api;

public sealed class StaffTokens
{
    private readonly SigningCredentials credentials;
    public string Issuer { get; }
    public string Audience { get; }
    public bool Enabled { get; }
    public SecurityKey ValidationKey { get; }
    public TimeSpan AccessLifetime => TimeSpan.FromMinutes(5);
    public TimeSpan RefreshLifetime => TimeSpan.FromDays(7);

    public StaffTokens(IConfiguration config)
    {
        Issuer = config["StaffJwt:Issuer"] ?? "unconfigured-staff-issuer";
        Audience = config["StaffJwt:Audience"] ?? "unconfigured-staff-audience";
        var configured = config["StaffJwt:SigningKey"];
        if (configured is not null && Encoding.UTF8.GetByteCount(configured) < 32)
            throw new InvalidOperationException("Staff JWT signing key must contain at least 32 UTF-8 bytes.");
        Enabled = !string.IsNullOrWhiteSpace(configured) &&
            !string.IsNullOrWhiteSpace(config["StaffJwt:Issuer"]) &&
            !string.IsNullOrWhiteSpace(config["StaffJwt:Audience"]);
        ValidationKey = new SymmetricSecurityKey(Enabled
            ? Encoding.UTF8.GetBytes(configured!) : RandomNumberGenerator.GetBytes(64));
        credentials = new SigningCredentials(ValidationKey, SecurityAlgorithms.HmacSha256);
    }
    public (string Token, DateTimeOffset ExpiresAtUtc) Issue(Guid staffId, Guid sessionId,
        string securityStamp, bool mfaVerified = false)
    {
        if (!Enabled) throw new AppException(AppError.Unavailable, "Staff token signing is not configured.");
        var now = DateTimeOffset.UtcNow;
        var expires = now.Add(AccessLifetime);
        var jwt = new JwtSecurityToken(Issuer, Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, staffId.ToString()),
             new Claim(ClaimTypes.NameIdentifier, staffId.ToString()),
             new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
             new Claim("sid", sessionId.ToString()), new Claim("sstamp", securityStamp),
             new Claim("amr", mfaVerified ? "mfa" : "pwd")],
            now.UtcDateTime, expires.UtcDateTime, credentials);
        return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }
    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidateIssuer = true, ValidIssuer = Issuer,
        ValidateAudience = true, ValidAudience = Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = ValidationKey,
        ValidateLifetime = true, RequireExpirationTime = true,
        RequireSignedTokens = true, ClockSkew = TimeSpan.FromSeconds(30)
    };
}

public static class StaffJwtValidation
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var claims = context.Principal;
        if (!Guid.TryParse(claims?.FindFirstValue(ClaimTypes.NameIdentifier), out var staffId) ||
            !Guid.TryParse(claims.FindFirstValue("sid"), out var sessionId))
        { context.Fail("Invalid staff token claims."); return; }
        var sessions = context.HttpContext.RequestServices.GetRequiredService<StaffRefreshSessions>();
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<StaffIdentityUser>>();
        var tenancy = context.HttpContext.RequestServices.GetRequiredService<ITenancyStore>();
        var mfa = context.HttpContext.RequestServices.GetRequiredService<SuperAdminMfaStore>();
        if (!sessions.IsActive(staffId, sessionId)) { context.Fail("Staff session revoked."); return; }
        var identity = await users.FindByIdAsync(staffId.ToString());
        var profile = await tenancy.GetStaffUserAsync(staffId);
        if (identity?.IsActive != true || profile?.IsActive != true ||
            identity.SecurityStamp != claims.FindFirstValue("sstamp") ||
            await users.IsLockedOutAsync(identity))
        { context.Fail("Staff account inactive."); return; }
        var memberships = await tenancy.GetMembershipsAsync(staffId);
        if (memberships.Any(x => x.IsActive && x.Role == SharannOS.Domain.OfficialRole.SharannOSSuperAdmin))
        {
            if (!mfa.IsEnabled(staffId) || !identity.TwoFactorEnabled ||
                !sessions.IsMfaVerified(staffId, sessionId) || claims.FindFirstValue("amr") != "mfa")
                context.Fail("Super Admin MFA required.");
            return;
        }
        foreach (var membership in memberships.Where(x => x.IsActive))
        {
            if (membership.OrganizationId is Guid orgId &&
                (await tenancy.GetOrganizationAsync(orgId))?.IsActive == true) return;
        }
        context.Fail("No active staff membership.");
    }
}
