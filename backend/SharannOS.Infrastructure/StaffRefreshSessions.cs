using System.Security.Cryptography;
using System.Text;

namespace SharannOS.Infrastructure;

public enum RefreshRotationStatus { Success, Invalid, Reused }
public sealed record RefreshRotation(RefreshRotationStatus Status, Guid StaffId, Guid SessionId, bool MfaVerified);

// Opaque token and CSRF secrets are generated outside the store. Only SHA-256 hashes are retained.
public sealed class StaffRefreshSessions
{
    private sealed class TokenRecord(Guid staffId, Guid sessionId, string hash, string csrfHash,
        DateTimeOffset expiresAtUtc, bool mfaVerified)
    {
        public Guid StaffId { get; } = staffId;
        public Guid SessionId { get; } = sessionId;
        public string Hash { get; } = hash;
        public string CsrfHash { get; } = csrfHash;
        public DateTimeOffset ExpiresAtUtc { get; } = expiresAtUtc;
        public bool MfaVerified { get; } = mfaVerified;
        public bool Rotated { get; set; }
    }
    private readonly object gate = new();
    private readonly Dictionary<string, TokenRecord> tokens = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> revokedSessions = [];

    public static string NewSecret(int bytes = 64) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public Guid Create(Guid staffId, string tokenHash, string csrfHash, DateTimeOffset expiresAtUtc,
        bool mfaVerified = false)
    {
        if (staffId == Guid.Empty || tokenHash.Length != 64 || csrfHash.Length != 64 ||
            expiresAtUtc <= DateTimeOffset.UtcNow) throw new ArgumentException("Valid staff session required.");
        lock (gate)
        {
            var sessionId = Guid.NewGuid();
            if (!tokens.TryAdd(tokenHash, new(staffId, sessionId, tokenHash, csrfHash, expiresAtUtc, mfaVerified)))
                throw new InvalidOperationException("Refresh token collision.");
            return sessionId;
        }
    }
    public bool IsActive(Guid staffId, Guid sessionId)
    {
        lock (gate) return !revokedSessions.Contains(sessionId) && tokens.Values.Any(x =>
            x.StaffId == staffId && x.SessionId == sessionId && !x.Rotated && x.ExpiresAtUtc > DateTimeOffset.UtcNow);
    }
    public bool IsMfaVerified(Guid staffId, Guid sessionId)
    {
        lock (gate) return IsActive(staffId, sessionId) && tokens.Values.Any(x =>
            x.StaffId == staffId && x.SessionId == sessionId && !x.Rotated && x.MfaVerified);
    }
    public RefreshRotation Rotate(string oldHash, string csrfHash, string newHash, DateTimeOffset expiresAtUtc)
    {
        lock (gate)
        {
            if (!tokens.TryGetValue(oldHash, out var prior)) return new(RefreshRotationStatus.Invalid, Guid.Empty, Guid.Empty, false);
            if (!SecureEquals(prior.CsrfHash, csrfHash))
                return new(RefreshRotationStatus.Invalid, Guid.Empty, Guid.Empty, false);
            if (prior.Rotated)
            {
                revokedSessions.Add(prior.SessionId);
                return new(RefreshRotationStatus.Reused, prior.StaffId, prior.SessionId, false);
            }
            if (revokedSessions.Contains(prior.SessionId) || prior.ExpiresAtUtc <= DateTimeOffset.UtcNow ||
                expiresAtUtc <= DateTimeOffset.UtcNow ||
                newHash.Length != 64 || tokens.ContainsKey(newHash))
                return new(RefreshRotationStatus.Invalid, Guid.Empty, Guid.Empty, false);
            prior.Rotated = true;
            tokens.Add(newHash, new(prior.StaffId, prior.SessionId, newHash, prior.CsrfHash,
                expiresAtUtc, prior.MfaVerified));
            return new(RefreshRotationStatus.Success, prior.StaffId, prior.SessionId, prior.MfaVerified);
        }
    }
    public bool RevokeByToken(string tokenHash, string csrfHash)
    {
        lock (gate)
        {
            if (!tokens.TryGetValue(tokenHash, out var token) || !SecureEquals(token.CsrfHash, csrfHash)) return false;
            revokedSessions.Add(token.SessionId);
            return true;
        }
    }
    public void RevokeSession(Guid sessionId) { lock (gate) revokedSessions.Add(sessionId); }
    public void RevokeAll(Guid staffId)
    {
        lock (gate)
            foreach (var sessionId in tokens.Values.Where(x => x.StaffId == staffId).Select(x => x.SessionId))
                revokedSessions.Add(sessionId);
    }
    private static bool SecureEquals(string a, string b) =>
        a.Length == b.Length && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
}
