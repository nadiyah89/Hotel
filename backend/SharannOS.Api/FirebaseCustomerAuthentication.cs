using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace SharannOS.Api;

public sealed record VerifiedCustomerIdentity(string Uid, string PhoneNumber);

public interface IFirebaseCustomerTokenVerifier
{
    Task<VerifiedCustomerIdentity?> VerifyAsync(string idToken, CancellationToken ct);
}

// Firebase Admin verifies the project, signature, issuer, audience and lifetime; checkRevoked
// also rejects disabled users and sessions revoked by Firebase. Credentials stay in ADC.
public sealed class FirebaseAdminCustomerTokenVerifier(IConfiguration config,
    ILogger<FirebaseAdminCustomerTokenVerifier> logger) : IFirebaseCustomerTokenVerifier
{
    private readonly object gate = new();
    private FirebaseAuth? auth;

    public async Task<VerifiedCustomerIdentity?> VerifyAsync(string idToken, CancellationToken ct)
    {
        var projectId = config["FirebaseCustomer:ProjectId"];
        if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(idToken)) return null;
        try
        {
            var firebaseAuth = GetAuth(projectId);
            var token = await firebaseAuth.VerifyIdTokenAsync(idToken, checkRevoked: true, ct);
            if (string.IsNullOrWhiteSpace(token.Uid) || token.Uid.Length > 128 ||
                !token.Claims.TryGetValue("phone_number", out var phoneClaim) ||
                phoneClaim is not string phone || !Regex.IsMatch(phone, @"^\+[1-9]\d{6,14}$") ||
                !token.Claims.TryGetValue("firebase", out var firebaseClaim) ||
                !IsPhoneProvider(firebaseClaim)) return null;
            return new VerifiedCustomerIdentity(token.Uid, phone);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger.LogWarning("Firebase customer token verification failed: {Reason}", error.GetType().Name);
            return null;
        }
    }

    private FirebaseAuth GetAuth(string projectId)
    {
        lock (gate)
        {
            if (auth is not null) return auth;
            var app = FirebaseApp.Create(new AppOptions
            {
                ProjectId = projectId,
                Credential = GoogleCredential.GetApplicationDefault()
            }, "SharannOSCustomer");
            return auth = FirebaseAuth.GetAuth(app);
        }
    }

    private static bool IsPhoneProvider(object value)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(value));
        return json.RootElement.ValueKind == JsonValueKind.Object &&
            json.RootElement.TryGetProperty("sign_in_provider", out var provider) &&
            provider.GetString() == "phone";
    }
}

public sealed class FirebaseCustomerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IFirebaseCustomerTokenVerifier verifier)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authorization = Request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();
        var identity = await verifier.VerifyAsync(authorization[7..].Trim(), Context.RequestAborted);
        if (identity is null) return AuthenticateResult.Fail("Valid Firebase phone identity required.");
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("firebase_uid", identity.Uid), new Claim("verified_phone_number", identity.PhoneNumber)],
            Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
