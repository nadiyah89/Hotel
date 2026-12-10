using Microsoft.AspNetCore.Identity;
using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.Api;

public sealed class SuperAdminProvisioningGate
{
    public SemaphoreSlim Lock { get; } = new(1, 1);
}

// Invoked only from the local operator console; never mapped to HTTP or Swagger.
public sealed class SuperAdminProvisioner(UserManager<StaffIdentityUser> identities,
    InMemoryTenancyStore tenancy, SuperAdminMfaStore mfa, SuperAdminMfaChallenges challenges,
    StaffRefreshSessions sessions,
    IAuditSink audit, SuperAdminProvisioningGate gate)
{
    public async Task<Guid> ProvisionInitialAsync(string operatorName, string email,
        string displayName, string password, CancellationToken ct = default)
    {
        RequireOperator(operatorName);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(displayName) ||
            string.IsNullOrWhiteSpace(password)) throw new AppException(AppError.Invalid, "Account fields are required.");
        await gate.Lock.WaitAsync(ct);
        try
        {
            var existing = tenancy.GetInitialPlatformMembership();
            if (existing is not null)
            {
                var prior = await identities.FindByIdAsync(existing.StaffUserId.ToString());
                if (prior?.IsActive == true && string.Equals(prior.Email, email.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    await identities.CheckPasswordAsync(prior, password)) return existing.StaffUserId;
                throw new AppException(AppError.Conflict, "Initial Super Admin already exists.");
            }
            if (await identities.FindByEmailAsync(email.Trim()) is not null)
                throw new AppException(AppError.Conflict, "Staff account already exists.");
            var id = Guid.NewGuid();
            var profile = new StaffUser(id, email, displayName);
            var identity = new StaffIdentityUser { Id = id, UserName = profile.Email,
                Email = profile.Email, DisplayName = profile.DisplayName, EmailConfirmed = true,
                LockoutEnabled = true, IsActive = true };
            var created = await identities.CreateAsync(identity, password);
            if (!created.Succeeded)
                throw new AppException(AppError.Invalid, string.Join("; ", created.Errors.Select(x => x.Description)));
            try
            {
                tenancy.AddProvisionedStaffUser(profile);
                tenancy.AddProvisionedPlatformMembership(new StaffMembership(Guid.NewGuid(), id,
                    null, OfficialRole.SharannOSSuperAdmin));
            }
            catch
            {
                tenancy.RemoveProvisionedStaffUser(id);
                await identities.DeleteAsync(identity);
                throw;
            }
            await audit.RecordAsync(new(DateTimeOffset.UtcNow, Guid.Empty,
                "superAdmin.initialProvisioned", $"operator:{operatorName}", id), ct);
            return id;
        }
        finally { gate.Lock.Release(); }
    }
    public async Task SetActiveAsync(string operatorName, Guid staffId, bool active, CancellationToken ct = default)
    {
        RequireOperator(operatorName);
        await gate.Lock.WaitAsync(ct);
        try
        {
            if (tenancy.GetInitialPlatformMembership()?.StaffUserId != staffId)
                throw new AppException(AppError.NotFound, "Super Admin not found.");
            var identity = await identities.FindByIdAsync(staffId.ToString())
                ?? throw new AppException(AppError.NotFound, "Identity account not found.");
            var profile = await tenancy.GetStaffUserAsync(staffId, ct)
                ?? throw new AppException(AppError.NotFound, "Staff profile not found.");
            identity.IsActive = active;
            var updated = await identities.UpdateAsync(identity);
            if (!updated.Succeeded) throw new AppException(AppError.Conflict, "Account status update failed.");
            if (active) profile.Activate(); else profile.Deactivate();
            sessions.RevokeAll(staffId);
            challenges.RevokeAll(staffId);
            await audit.RecordAsync(new(DateTimeOffset.UtcNow, Guid.Empty,
                active ? "superAdmin.activated" : "superAdmin.deactivated", $"operator:{operatorName}", staffId), ct);
        }
        finally { gate.Lock.Release(); }
    }
    public async Task ResetMfaAsync(string operatorName, Guid staffId, CancellationToken ct = default)
    {
        RequireOperator(operatorName);
        await gate.Lock.WaitAsync(ct);
        try
        {
            if (tenancy.GetInitialPlatformMembership()?.StaffUserId != staffId)
                throw new AppException(AppError.NotFound, "Super Admin not found.");
            var identity = await identities.FindByIdAsync(staffId.ToString())
                ?? throw new AppException(AppError.NotFound, "Identity account not found.");
            var changed = await identities.SetTwoFactorEnabledAsync(identity, false);
            if (!changed.Succeeded) throw new AppException(AppError.Conflict, "MFA status update failed.");
            mfa.Reset(staffId);
            sessions.RevokeAll(staffId);
            challenges.RevokeAll(staffId);
            await audit.RecordAsync(new(DateTimeOffset.UtcNow, Guid.Empty,
                "superAdmin.mfaReset", $"operator:{operatorName}", staffId), ct);
        }
        finally { gate.Lock.Release(); }
    }
    private static void RequireOperator(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new AppException(AppError.Forbidden, "Trusted operator identity required.");
    }
}
