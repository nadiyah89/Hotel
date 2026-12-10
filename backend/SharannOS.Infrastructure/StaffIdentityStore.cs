using Microsoft.AspNetCore.Identity;

namespace SharannOS.Infrastructure;

// Same GUID as the domain StaffUser; Identity credentials never enter domain or API responses.
public sealed class StaffIdentityUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    internal StaffIdentityUser Copy() => new()
    {
        Id = Id, UserName = UserName, NormalizedUserName = NormalizedUserName,
        Email = Email, NormalizedEmail = NormalizedEmail, EmailConfirmed = EmailConfirmed,
        PasswordHash = PasswordHash, SecurityStamp = SecurityStamp,
        ConcurrencyStamp = ConcurrencyStamp, PhoneNumber = PhoneNumber,
        PhoneNumberConfirmed = PhoneNumberConfirmed, TwoFactorEnabled = TwoFactorEnabled,
        LockoutEnd = LockoutEnd, LockoutEnabled = LockoutEnabled,
        AccessFailedCount = AccessFailedCount, DisplayName = DisplayName, IsActive = IsActive
    };
}

// Temporary process-local Identity user store; no registration or seeding path is exposed.
public sealed class InMemoryStaffIdentityStore : IUserPasswordStore<StaffIdentityUser>,
    IUserEmailStore<StaffIdentityUser>, IUserLockoutStore<StaffIdentityUser>,
    IUserSecurityStampStore<StaffIdentityUser>, IUserTwoFactorStore<StaffIdentityUser>
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, StaffIdentityUser> users = [];

    public Task<IdentityResult> CreateAsync(StaffIdentityUser user, CancellationToken ct)
    {
        lock (gate)
        {
            if (users.ContainsKey(user.Id) || users.Values.Any(x =>
                x.NormalizedEmail == user.NormalizedEmail || x.NormalizedUserName == user.NormalizedUserName))
                return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "DuplicateUser", Description = "Staff account already exists." }));
            users.Add(user.Id, user.Copy());
            return Task.FromResult(IdentityResult.Success);
        }
    }
    public Task<IdentityResult> UpdateAsync(StaffIdentityUser user, CancellationToken ct)
    {
        lock (gate)
        {
            if (!users.TryGetValue(user.Id, out var current) || current.ConcurrencyStamp != user.ConcurrencyStamp)
                return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "ConcurrencyFailure", Description = "Staff account changed." }));
            if (users.Values.Any(x => x.Id != user.Id &&
                (x.NormalizedEmail == user.NormalizedEmail || x.NormalizedUserName == user.NormalizedUserName)))
                return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "DuplicateUser", Description = "Staff account already exists." }));
            user.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            users[user.Id] = user.Copy();
            return Task.FromResult(IdentityResult.Success);
        }
    }
    public Task<IdentityResult> DeleteAsync(StaffIdentityUser user, CancellationToken ct)
    { lock (gate) { users.Remove(user.Id); return Task.FromResult(IdentityResult.Success); } }
    public Task<StaffIdentityUser?> FindByIdAsync(string id, CancellationToken ct)
    { lock (gate) return Task.FromResult(Guid.TryParse(id, out var key) && users.TryGetValue(key, out var user) ? user.Copy() : null); }
    public Task<StaffIdentityUser?> FindByNameAsync(string normalizedUserName, CancellationToken ct)
    { lock (gate) return Task.FromResult(users.Values.FirstOrDefault(x => x.NormalizedUserName == normalizedUserName)?.Copy()); }
    public Task<StaffIdentityUser?> FindByEmailAsync(string normalizedEmail, CancellationToken ct)
    { lock (gate) return Task.FromResult(users.Values.FirstOrDefault(x => x.NormalizedEmail == normalizedEmail)?.Copy()); }
    public Task<string> GetUserIdAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.Id.ToString());
    public Task<string?> GetUserNameAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.UserName);
    public Task SetUserNameAsync(StaffIdentityUser user, string? name, CancellationToken ct) { user.UserName = name; return Task.CompletedTask; }
    public Task<string?> GetNormalizedUserNameAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.NormalizedUserName);
    public Task SetNormalizedUserNameAsync(StaffIdentityUser user, string? name, CancellationToken ct) { user.NormalizedUserName = name; return Task.CompletedTask; }
    public Task SetPasswordHashAsync(StaffIdentityUser user, string? hash, CancellationToken ct) { user.PasswordHash = hash; return Task.CompletedTask; }
    public Task<string?> GetPasswordHashAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.PasswordHash);
    public Task<bool> HasPasswordAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.PasswordHash is not null);
    public Task SetEmailAsync(StaffIdentityUser user, string? email, CancellationToken ct) { user.Email = email; return Task.CompletedTask; }
    public Task<string?> GetEmailAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.Email);
    public Task<bool> GetEmailConfirmedAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.EmailConfirmed);
    public Task SetEmailConfirmedAsync(StaffIdentityUser user, bool confirmed, CancellationToken ct) { user.EmailConfirmed = confirmed; return Task.CompletedTask; }
    public Task<string?> GetNormalizedEmailAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.NormalizedEmail);
    public Task SetNormalizedEmailAsync(StaffIdentityUser user, string? normalizedEmail, CancellationToken ct) { user.NormalizedEmail = normalizedEmail; return Task.CompletedTask; }
    public Task<DateTimeOffset?> GetLockoutEndDateAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.LockoutEnd);
    public Task SetLockoutEndDateAsync(StaffIdentityUser user, DateTimeOffset? end, CancellationToken ct) { user.LockoutEnd = end; return Task.CompletedTask; }
    public Task<int> IncrementAccessFailedCountAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(++user.AccessFailedCount);
    public Task ResetAccessFailedCountAsync(StaffIdentityUser user, CancellationToken ct) { user.AccessFailedCount = 0; return Task.CompletedTask; }
    public Task<int> GetAccessFailedCountAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.AccessFailedCount);
    public Task<bool> GetLockoutEnabledAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.LockoutEnabled);
    public Task SetLockoutEnabledAsync(StaffIdentityUser user, bool enabled, CancellationToken ct) { user.LockoutEnabled = enabled; return Task.CompletedTask; }
    public Task<string?> GetSecurityStampAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.SecurityStamp);
    public Task SetSecurityStampAsync(StaffIdentityUser user, string stamp, CancellationToken ct) { user.SecurityStamp = stamp; return Task.CompletedTask; }
    public Task SetTwoFactorEnabledAsync(StaffIdentityUser user, bool enabled, CancellationToken ct) { user.TwoFactorEnabled = enabled; return Task.CompletedTask; }
    public Task<bool> GetTwoFactorEnabledAsync(StaffIdentityUser user, CancellationToken ct) => Task.FromResult(user.TwoFactorEnabled);
    public void Dispose() { }
}
