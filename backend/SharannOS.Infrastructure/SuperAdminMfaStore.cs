using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharannOS.Infrastructure;

public static class TotpAuthenticator
{
    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(20);
    public static string Base32(byte[] bytes)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var output = new StringBuilder();
        var buffer = 0; var bits = 0;
        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value; bits += 8;
            while (bits >= 5) { bits -= 5; output.Append(alphabet[(buffer >> bits) & 31]); }
        }
        if (bits > 0) output.Append(alphabet[(buffer << (5 - bits)) & 31]);
        return output.ToString();
    }
    public static long? Verify(byte[] secret, string code, DateTimeOffset now, long lastAcceptedCounter)
    {
        if (code?.Length != 6 || !code.All(char.IsAsciiDigit)) return null;
        var current = now.ToUnixTimeSeconds() / 30;
        for (var counter = current - 1; counter <= current + 1; counter++)
        {
            if (counter <= lastAcceptedCounter || counter < 0) continue;
            var expected = Code(secret, counter);
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected),
                Encoding.ASCII.GetBytes(code))) return counter;
        }
        return null;
    }
    public static string Code(byte[] secret, long counter)
    {
        var bytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        var hash = HMACSHA1.HashData(secret, bytes);
        var offset = hash[^1] & 0x0f;
        var number = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) |
                     (hash[offset + 2] << 8) | hash[offset + 3];
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }
}

public sealed class SuperAdminMfaStore
{
    private sealed class State
    {
        public byte[]? PendingSecret;
        public byte[]? ActiveSecret;
        public long LastAcceptedCounter = -1;
        public HashSet<string> RecoveryHashes = new(StringComparer.Ordinal);
    }
    private readonly object gate = new();
    private readonly Dictionary<Guid, State> states = [];
    public bool IsEnabled(Guid staffId)
    { lock (gate) return states.TryGetValue(staffId, out var value) && value.ActiveSecret is not null; }
    public byte[] BeginEnrollment(Guid staffId)
    {
        lock (gate)
        {
            if (!states.TryGetValue(staffId, out var state)) states.Add(staffId, state = new State());
            if (state.ActiveSecret is not null) throw new InvalidOperationException("MFA already enabled.");
            state.PendingSecret ??= TotpAuthenticator.NewSecret();
            return (byte[])state.PendingSecret.Clone();
        }
    }
    public bool ConfirmEnrollment(Guid staffId, string code, DateTimeOffset now, IEnumerable<string> recoveryHashes)
    {
        lock (gate)
        {
            if (!states.TryGetValue(staffId, out var state) || state.PendingSecret is null || state.ActiveSecret is not null)
                return false;
            var counter = TotpAuthenticator.Verify(state.PendingSecret, code, now, state.LastAcceptedCounter);
            if (counter is null) return false;
            var hashes = recoveryHashes.ToHashSet(StringComparer.Ordinal);
            if (hashes.Count < 8 || hashes.Any(x => x.Length != 64)) return false;
            state.ActiveSecret = state.PendingSecret;
            state.PendingSecret = null;
            state.LastAcceptedCounter = counter.Value;
            state.RecoveryHashes = hashes;
            return true;
        }
    }
    public bool VerifyTotp(Guid staffId, string code, DateTimeOffset now)
    {
        lock (gate)
        {
            if (!states.TryGetValue(staffId, out var state) || state.ActiveSecret is null) return false;
            var counter = TotpAuthenticator.Verify(state.ActiveSecret, code, now, state.LastAcceptedCounter);
            if (counter is null) return false;
            state.LastAcceptedCounter = counter.Value;
            return true;
        }
    }
    public bool UseRecoveryCode(Guid staffId, string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;
        lock (gate)
            return states.TryGetValue(staffId, out var state) && state.ActiveSecret is not null &&
                state.RecoveryHashes.Remove(StaffRefreshSessions.Hash(code.Trim()));
    }
    public bool ReplaceRecoveryCodes(Guid staffId, IEnumerable<string> hashes)
    {
        lock (gate)
        {
            if (!states.TryGetValue(staffId, out var state) || state.ActiveSecret is null) return false;
            var replacement = hashes.ToHashSet(StringComparer.Ordinal);
            if (replacement.Count < 8 || replacement.Any(x => x.Length != 64)) return false;
            state.RecoveryHashes = replacement;
            return true;
        }
    }
    public int RecoveryCodesRemaining(Guid staffId)
    { lock (gate) return states.TryGetValue(staffId, out var state) ? state.RecoveryHashes.Count : 0; }
    public void Reset(Guid staffId) { lock (gate) states.Remove(staffId); }
}

public sealed class SuperAdminMfaChallenges
{
    public sealed record ChallengeIdentity(Guid StaffId, string SecurityStamp);
    private sealed class Challenge(Guid staffId, string securityStamp, DateTimeOffset expiresAt)
    {
        public Guid StaffId { get; } = staffId;
        public string SecurityStamp { get; } = securityStamp;
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
        public int Failures { get; set; }
        public bool Consumed { get; set; }
    }
    private readonly object gate = new();
    private readonly Dictionary<string, Challenge> challenges = new(StringComparer.Ordinal);
    public string Issue(Guid staffId, string securityStamp)
    {
        var token = StaffRefreshSessions.NewSecret(32);
        lock (gate) challenges.Add(StaffRefreshSessions.Hash(token),
            new(staffId, securityStamp, DateTimeOffset.UtcNow.AddMinutes(5)));
        return token;
    }
    public ChallengeIdentity? Check(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        lock (gate)
            return challenges.TryGetValue(StaffRefreshSessions.Hash(token), out var challenge) &&
                !challenge.Consumed && challenge.Failures < 5 && challenge.ExpiresAt > DateTimeOffset.UtcNow
                ? new(challenge.StaffId, challenge.SecurityStamp) : null;
    }
    public void Fail(string token)
    {
        lock (gate)
            if (challenges.TryGetValue(StaffRefreshSessions.Hash(token), out var challenge)) challenge.Failures++;
    }
    public bool Consume(string token)
    {
        lock (gate)
        {
            if (Check(token) is null) return false;
            challenges[StaffRefreshSessions.Hash(token)].Consumed = true;
            return true;
        }
    }
    public void RevokeAll(Guid staffId)
    {
        lock (gate)
            foreach (var challenge in challenges.Values.Where(x => x.StaffId == staffId)) challenge.Consumed = true;
    }
}
