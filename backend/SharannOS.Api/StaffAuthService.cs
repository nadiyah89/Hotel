using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;
using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.Api;

public sealed record StaffMembershipContext(Guid? OrganizationId, OfficialRole Role,
    bool AllProperties, IReadOnlyList<Guid> PropertyIds, IReadOnlyList<string> Permissions);
public sealed record StaffProfile(Guid Id, string Email, string DisplayName,
    IReadOnlyList<StaffMembershipContext> Memberships);
public sealed record StaffTokenResult(string AccessToken, DateTimeOffset ExpiresAtUtc, StaffProfile Profile);
public sealed record StaffLoginResult(StaffTokenResult Token, string RefreshSecret, string CsrfSecret);
public sealed record StaffMfaChallenge(string ChallengeToken, bool EnrollmentRequired);
public sealed record StaffLoginOutcome(StaffLoginResult? Session, StaffMfaChallenge? Challenge);

public sealed class StaffLoginLocks
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> gates = new();
    public SemaphoreSlim For(Guid staffId) => gates.GetOrAdd(staffId, _ => new SemaphoreSlim(1, 1));
}

public sealed class StaffAuthService(UserManager<StaffIdentityUser> users, ITenancyStore tenancy,
    StaffRefreshSessions sessions, StaffTokens tokens, IAuditSink audit, StaffLoginLocks loginLocks,
    SuperAdminMfaStore mfa, SuperAdminMfaChallenges challenges)
{
    public async Task<StaffLoginOutcome> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        if (!tokens.Enabled) throw new AppException(AppError.Unavailable, "Staff JWT signing is not configured.");
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            throw new AppException(AppError.Forbidden, "Invalid staff credentials.");
        var found = await users.FindByEmailAsync(email.Trim());
        if (found is null)
            throw new AppException(AppError.Forbidden, "Invalid staff credentials.");
        var gate = loginLocks.For(found.Id);
        await gate.WaitAsync(ct);
        try
        {
            var user = await users.FindByIdAsync(found.Id.ToString());
            if (user is null || !user.IsActive || await users.IsLockedOutAsync(user))
                throw new AppException(AppError.Forbidden, "Invalid staff credentials.");
            if (!await users.CheckPasswordAsync(user, password))
            {
                var failed = await users.AccessFailedAsync(user);
                if (!failed.Succeeded) throw new AppException(AppError.Unavailable, "Staff login state could not be saved.");
                await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id, "staff.login.failed", "staff", user.Id), ct);
                throw new AppException(AppError.Forbidden, "Invalid staff credentials.");
            }
            var profile = await ProfileAsync(user.Id, ct);
            if (profile.Memberships.Any(x => x.Role == OfficialRole.SharannOSSuperAdmin))
            {
                var challenge = challenges.Issue(user.Id, user.SecurityStamp ?? "");
                await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id,
                    "staff.login.mfaRequired", "staff", user.Id), ct);
                return new(null, new(challenge, !mfa.IsEnabled(user.Id)));
            }
            var reset = await users.ResetAccessFailedCountAsync(user);
            if (!reset.Succeeded) throw new AppException(AppError.Unavailable, "Staff login state could not be saved.");
            return new(await CreateSessionAsync(user, profile, false, ct), null);
        }
        finally { gate.Release(); }
    }
    public async Task<StaffLoginResult> RefreshAsync(string refresh, string csrf, CancellationToken ct = default)
    {
        if (!tokens.Enabled) throw new AppException(AppError.Unavailable, "Staff JWT signing is not configured.");
        if (string.IsNullOrWhiteSpace(refresh) || string.IsNullOrWhiteSpace(csrf))
            throw new AppException(AppError.Forbidden, "Invalid refresh session.");
        var next = StaffRefreshSessions.NewSecret();
        var rotation = sessions.Rotate(StaffRefreshSessions.Hash(refresh), StaffRefreshSessions.Hash(csrf),
            StaffRefreshSessions.Hash(next), DateTimeOffset.UtcNow.Add(tokens.RefreshLifetime));
        if (rotation.Status != RefreshRotationStatus.Success)
        {
            if (rotation.Status == RefreshRotationStatus.Reused)
                await audit.RecordAsync(new(DateTimeOffset.UtcNow, rotation.StaffId,
                    "staff.refresh.reuse", "session", rotation.SessionId), ct);
            throw new AppException(AppError.Forbidden, "Invalid refresh session.");
        }
        try
        {
            var profile = await ProfileAsync(rotation.StaffId, ct);
            var user = await users.FindByIdAsync(rotation.StaffId.ToString());
            if (user?.IsActive != true || await users.IsLockedOutAsync(user))
                throw new AppException(AppError.Forbidden, "Staff account unavailable.");
            if (profile.Memberships.Any(x => x.Role == OfficialRole.SharannOSSuperAdmin) &&
                (!rotation.MfaVerified || !mfa.IsEnabled(user.Id) || !user.TwoFactorEnabled))
                throw new AppException(AppError.Forbidden, "Super Admin MFA required.");
            var issued = tokens.Issue(user.Id, rotation.SessionId, user.SecurityStamp ?? "", rotation.MfaVerified);
            return new(new(issued.Token, issued.ExpiresAtUtc, profile), next, csrf);
        }
        catch { sessions.RevokeSession(rotation.SessionId); throw; }
    }
    public bool Logout(string refresh, string csrf) =>
        !string.IsNullOrWhiteSpace(refresh) && !string.IsNullOrWhiteSpace(csrf) &&
        sessions.RevokeByToken(StaffRefreshSessions.Hash(refresh), StaffRefreshSessions.Hash(csrf));
    public void LogoutAll(Guid staffId) => sessions.RevokeAll(staffId);

    internal async Task<StaffLoginResult> CompleteSuperAdminMfaAsync(Guid staffId, CancellationToken ct = default)
    {
        var profile = await ProfileAsync(staffId, ct);
        var user = await users.FindByIdAsync(staffId.ToString());
        if (user?.IsActive != true || await users.IsLockedOutAsync(user) ||
            !profile.Memberships.Any(x => x.Role == OfficialRole.SharannOSSuperAdmin) ||
            !mfa.IsEnabled(staffId) || !user.TwoFactorEnabled)
            throw new AppException(AppError.Forbidden, "Super Admin MFA is not enabled.");
        return await CreateSessionAsync(user, profile, true, ct);
    }

    private async Task<StaffLoginResult> CreateSessionAsync(StaffIdentityUser user,
        StaffProfile profile, bool mfaVerified, CancellationToken ct)
    {
        var refresh = StaffRefreshSessions.NewSecret();
        var csrf = StaffRefreshSessions.NewSecret(32);
        var sessionId = sessions.Create(user.Id, StaffRefreshSessions.Hash(refresh),
            StaffRefreshSessions.Hash(csrf), DateTimeOffset.UtcNow.Add(tokens.RefreshLifetime), mfaVerified);
        var issued = tokens.Issue(user.Id, sessionId, user.SecurityStamp ?? "", mfaVerified);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id, "staff.login.success", "session", sessionId), ct);
        return new(new(issued.Token, issued.ExpiresAtUtc, profile), refresh, csrf);
    }

    public async Task<StaffProfile> ProfileAsync(Guid staffId, CancellationToken ct = default)
    {
        var identity = await users.FindByIdAsync(staffId.ToString());
        var staff = await tenancy.GetStaffUserAsync(staffId, ct);
        if (identity?.IsActive != true || staff?.IsActive != true)
            throw new AppException(AppError.Forbidden, "Staff account inactive.");
        var contexts = new List<StaffMembershipContext>();
        foreach (var membership in await tenancy.GetMembershipsAsync(staffId, ct))
        {
            if (!membership.IsActive) continue;
            if (membership.Role == OfficialRole.SharannOSSuperAdmin)
            {
                contexts.Add(new(null, membership.Role, true, [],
                    RolePermissions.For(membership.Role).Order().ToArray()));
                continue;
            }
            if (membership.OrganizationId is not Guid orgId ||
                (await tenancy.GetOrganizationAsync(orgId, ct))?.IsActive != true) continue;
            var allProperties = membership.Role == OfficialRole.OrganizationAdmin;
            var properties = new List<Guid>();
            if (!allProperties)
                foreach (var assignment in await tenancy.GetAssignmentsAsync(membership.Id, ct))
                {
                    var property = await tenancy.GetPropertyAsync(assignment.PropertyId, ct);
                    if (assignment.IsActive && property?.IsActive == true && property.OrganizationId == orgId)
                        properties.Add(property.Id);
                }
            contexts.Add(new(orgId, membership.Role, allProperties, properties.Distinct().ToArray(),
                RolePermissions.For(membership.Role).Order().ToArray()));
        }
        if (contexts.Count == 0) throw new AppException(AppError.Forbidden, "No active staff membership.");
        return new(staff.Id, staff.Email, staff.DisplayName, contexts);
    }
}
