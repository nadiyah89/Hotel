using Microsoft.AspNetCore.Identity;
using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.Api;

public sealed record MfaEnrollment(string AuthenticatorKey, string OtpAuthUri);
public sealed record MfaCompletion(StaffLoginResult Session, IReadOnlyList<string>? RecoveryCodes);
public sealed record RecoveryCodeRotation(IReadOnlyList<string> RecoveryCodes);

public sealed class SuperAdminMfaService(SuperAdminMfaStore mfa, SuperAdminMfaChallenges challenges,
    UserManager<StaffIdentityUser> users, StaffAuthService auth, StaffLoginLocks loginLocks,
    IAuditSink audit)
{
    public async Task<MfaEnrollment> BeginEnrollmentAsync(string challengeToken, CancellationToken ct = default)
    {
        var user = await RequireChallengeUserAsync(challengeToken, ct);
        if (mfa.IsEnabled(user.Id)) throw new AppException(AppError.Conflict, "MFA is already enabled.");
        var secret = TotpAuthenticator.Base32(mfa.BeginEnrollment(user.Id));
        var label = Uri.EscapeDataString($"SharannOS:{user.Email}");
        var uri = $"otpauth://totp/{label}?secret={secret}&issuer=SharannOS&algorithm=SHA1&digits=6&period=30";
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id, "superAdmin.mfa.enrollmentStarted", "staff", user.Id), ct);
        return new(secret, uri);
    }
    public async Task<MfaCompletion> ConfirmEnrollmentAsync(string challengeToken, string code,
        CancellationToken ct = default)
    {
        var user = await RequireChallengeUserAsync(challengeToken, ct);
        var gate = loginLocks.For(user.Id);
        await gate.WaitAsync(ct);
        try
        {
            var recovery = GenerateRecoveryCodes();
            if (!mfa.ConfirmEnrollment(user.Id, code, DateTimeOffset.UtcNow,
                recovery.Select(StaffRefreshSessions.Hash)))
                await FailAsync(user, challengeToken, "superAdmin.mfa.enrollmentFailed", ct);
            var enabled = await users.SetTwoFactorEnabledAsync(user, true);
            if (!enabled.Succeeded)
            {
                mfa.Reset(user.Id);
                throw new AppException(AppError.Unavailable, "MFA activation failed.");
            }
            var reset = await users.ResetAccessFailedCountAsync(user);
            if (!reset.Succeeded) throw new AppException(AppError.Unavailable, "MFA login state could not be saved.");
            challenges.Consume(challengeToken);
            await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id, "superAdmin.mfa.enabled", "staff", user.Id), ct);
            return new(await auth.CompleteSuperAdminMfaAsync(user.Id, ct), recovery);
        }
        finally { gate.Release(); }
    }
    public async Task<MfaCompletion> VerifyAsync(string challengeToken, string proof,
        bool useRecoveryCode, CancellationToken ct = default)
    {
        var user = await RequireChallengeUserAsync(challengeToken, ct);
        var gate = loginLocks.For(user.Id);
        await gate.WaitAsync(ct);
        try
        {
            if (!mfa.IsEnabled(user.Id) || !user.TwoFactorEnabled)
                throw new AppException(AppError.Forbidden, "Super Admin MFA enrollment required.");
            var valid = useRecoveryCode ? mfa.UseRecoveryCode(user.Id, proof) :
                mfa.VerifyTotp(user.Id, proof, DateTimeOffset.UtcNow);
            if (!valid) await FailAsync(user, challengeToken,
                useRecoveryCode ? "superAdmin.mfa.recoveryFailed" : "superAdmin.mfa.verificationFailed", ct);
            challenges.Consume(challengeToken);
            var reset = await users.ResetAccessFailedCountAsync(user);
            if (!reset.Succeeded) throw new AppException(AppError.Unavailable, "MFA login state could not be saved.");
            if (useRecoveryCode)
                await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id,
                    "superAdmin.mfa.recoveryUsed", "staff", user.Id), ct);
            else
                await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id,
                    "superAdmin.mfa.verified", "staff", user.Id), ct);
            return new(await auth.CompleteSuperAdminMfaAsync(user.Id, ct), null);
        }
        finally { gate.Release(); }
    }
    public async Task<RecoveryCodeRotation> RotateRecoveryCodesAsync(Guid staffId, string totp,
        CancellationToken ct = default)
    {
        var gate = loginLocks.For(staffId);
        await gate.WaitAsync(ct);
        try
        {
            var profile = await auth.ProfileAsync(staffId, ct);
            var user = await users.FindByIdAsync(staffId.ToString());
            if (user?.IsActive != true || await users.IsLockedOutAsync(user) ||
                !profile.Memberships.Any(x => x.Role == OfficialRole.SharannOSSuperAdmin))
                throw new AppException(AppError.Forbidden, "Verified Super Admin TOTP required.");
            if (!mfa.VerifyTotp(staffId, totp, DateTimeOffset.UtcNow))
            {
                var failed = await users.AccessFailedAsync(user);
                if (!failed.Succeeded) throw new AppException(AppError.Unavailable, "MFA failure state could not be saved.");
                await audit.RecordAsync(new(DateTimeOffset.UtcNow, staffId,
                    "superAdmin.mfa.recoveryRotationFailed", "staff", staffId), ct);
                throw new AppException(AppError.Forbidden, "Verified Super Admin TOTP required.");
            }
            var reset = await users.ResetAccessFailedCountAsync(user);
            if (!reset.Succeeded) throw new AppException(AppError.Unavailable, "MFA state could not be saved.");
            var codes = GenerateRecoveryCodes();
            if (!mfa.ReplaceRecoveryCodes(staffId, codes.Select(StaffRefreshSessions.Hash)))
                throw new AppException(AppError.Conflict, "MFA recovery codes cannot be rotated.");
            await audit.RecordAsync(new(DateTimeOffset.UtcNow, staffId,
                "superAdmin.mfa.recoveryRotated", "staff", staffId), ct);
            return new(codes);
        }
        finally { gate.Release(); }
    }
    private async Task<StaffIdentityUser> RequireChallengeUserAsync(string challengeToken, CancellationToken ct)
    {
        var challenge = challenges.Check(challengeToken)
            ?? throw new AppException(AppError.Forbidden, "MFA challenge is invalid or expired.");
        var user = await users.FindByIdAsync(challenge.StaffId.ToString());
        if (user?.IsActive != true || user.SecurityStamp != challenge.SecurityStamp ||
            await users.IsLockedOutAsync(user))
            throw new AppException(AppError.Forbidden, "MFA challenge is invalid or expired.");
        var profile = await auth.ProfileAsync(user.Id, ct);
        if (!profile.Memberships.Any(x => x.Role == OfficialRole.SharannOSSuperAdmin))
            throw new AppException(AppError.Forbidden, "Super Admin membership required.");
        return user;
    }
    private async Task FailAsync(StaffIdentityUser user, string challengeToken, string action,
        CancellationToken ct)
    {
        challenges.Fail(challengeToken);
        var failed = await users.AccessFailedAsync(user);
        if (!failed.Succeeded) throw new AppException(AppError.Unavailable, "MFA failure state could not be saved.");
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, user.Id, action, "staff", user.Id), ct);
        throw new AppException(AppError.Forbidden, "MFA verification failed.");
    }
    private static IReadOnlyList<string> GenerateRecoveryCodes() =>
        Enumerable.Range(0, 10).Select(_ => StaffRefreshSessions.NewSecret(16)).ToArray();
}
