using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharannOS.Api;
using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.SecurityTests;

public sealed class SuperAdminMfaTests
{
    [Fact]
    public async Task OperatorBootstrapRequiresMfaAndRecoveryCodesAreSingleUse()
    {
        var audit = new CapturingAudit();
        var signingKey = StaffRefreshSessions.NewSecret();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("StaffJwt:Issuer", "sharannos-test-issuer");
            builder.UseSetting("StaffJwt:Audience", "sharannos-test-staff");
            builder.UseSetting("StaffJwt:SigningKey", signingKey);
            builder.UseSetting("Swagger:OpenBrowser", "false");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAuditSink>();
                services.AddSingleton<IAuditSink>(audit);
            });
        });
        const string email = "root@example.test";
        const string password = "Strong#Password123";
        Guid id;
        using (var scope = app.Services.CreateScope())
        {
            var provisioner = scope.ServiceProvider.GetRequiredService<SuperAdminProvisioner>();
            id = await provisioner.ProvisionInitialAsync("TEST\\operator", email, "Root", password);
            Assert.Equal(id, await provisioner.ProvisionInitialAsync("TEST\\operator", email, "Root", password));
            await Assert.ThrowsAsync<AppException>(() => provisioner.ProvisionInitialAsync(
                "TEST\\operator", "other@example.test", "Other", password));
            var tenancy = scope.ServiceProvider.GetRequiredService<InMemoryTenancyStore>();
            Assert.Equal(OfficialRole.SharannOSSuperAdmin, tenancy.GetInitialPlatformMembership()!.Role);
            Assert.Single(await tenancy.GetMembershipsAsync(id));
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<StaffIdentityUser>>();
            var user = await manager.FindByIdAsync(id.ToString());
            Assert.NotNull(user);
            Assert.NotEqual(password, user.PasswordHash);
            Assert.False(user.TwoFactorEnabled);
        }
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions
        { BaseAddress = new Uri("https://localhost") });
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        json.Converters.Add(new JsonStringEnumConverter());
        var swagger = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        Assert.DoesNotContain(swagger.GetProperty("paths").EnumerateObject(),
            x => x.Name.Contains("provision", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/v1/staff-auth/provision", null)).StatusCode);

        var login = await client.PostAsJsonAsync("/api/v1/staff-auth/login", new StaffLoginRequest(email, password));
        Assert.Equal(HttpStatusCode.Accepted, login.StatusCode);
        Assert.False(login.Headers.TryGetValues("Set-Cookie", out _));
        var challenge = await login.Content.ReadFromJsonAsync<StaffMfaChallenge>(json);
        Assert.NotNull(challenge);
        Assert.True(challenge.EnrollmentRequired);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);

        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<StaffIdentityUser>>();
            var user = (await manager.FindByIdAsync(id.ToString()))!;
            var sessions = scope.ServiceProvider.GetRequiredService<StaffRefreshSessions>();
            var rawRefresh = StaffRefreshSessions.NewSecret();
            var rawCsrf = StaffRefreshSessions.NewSecret();
            var sid = sessions.Create(id, StaffRefreshSessions.Hash(rawRefresh),
                StaffRefreshSessions.Hash(rawCsrf), DateTimeOffset.UtcNow.AddMinutes(5));
            var forgedPasswordOnly = scope.ServiceProvider.GetRequiredService<StaffTokens>()
                .Issue(id, sid, user.SecurityStamp ?? "").Token;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forgedPasswordOnly);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
            client.DefaultRequestHeaders.Authorization = null;
            var auth = scope.ServiceProvider.GetRequiredService<StaffAuthService>();
            await Assert.ThrowsAsync<AppException>(() => auth.RefreshAsync(rawRefresh, rawCsrf));
            Assert.False(sessions.IsActive(id, sid));
        }

        var enroll = await client.PostAsJsonAsync("/api/v1/staff-auth/mfa/enrollment",
            new MfaChallengeRequest(challenge.ChallengeToken));
        Assert.Equal(HttpStatusCode.OK, enroll.StatusCode);
        var enrollment = await enroll.Content.ReadFromJsonAsync<MfaEnrollment>(json);
        Assert.NotNull(enrollment);
        Assert.StartsWith("otpauth://totp/", enrollment.OtpAuthUri);
        var secret = app.Services.GetRequiredService<SuperAdminMfaStore>().BeginEnrollment(id);
        Assert.Equal(enrollment.AuthenticatorKey, TotpAuthenticator.Base32(secret));
        var code = TotpAuthenticator.Code(secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        var confirm = await client.PostAsJsonAsync("/api/v1/staff-auth/mfa/enrollment/confirm",
            new MfaCodeRequest(challenge.ChallengeToken, code));
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var completed = await confirm.Content.ReadFromJsonAsync<StaffMfaCompletionResponse>(json);
        Assert.NotNull(completed);
        Assert.Equal(10, completed.RecoveryCodes!.Count);
        Assert.Equal(10, app.Services.GetRequiredService<SuperAdminMfaStore>().RecoveryCodesRemaining(id));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", completed.Session.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);

        var csrf = confirm.Headers.GetValues("Set-Cookie")
            .Single(x => x.StartsWith("sharannos_staff_csrf=", StringComparison.Ordinal))
            .Split(';')[0].Split('=', 2)[1];
        client.DefaultRequestHeaders.Add("X-CSRF-Token", csrf);
        var refreshed = await client.PostAsync("/api/v1/staff-auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var refreshedSession = (await refreshed.Content.ReadFromJsonAsync<StaffTokenResult>(json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", refreshedSession.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/staff-auth/logout", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        var loginAgain = await client.PostAsJsonAsync("/api/v1/staff-auth/login", new StaffLoginRequest(email, password));
        Assert.Equal(HttpStatusCode.Accepted, loginAgain.StatusCode);
        var second = (await loginAgain.Content.ReadFromJsonAsync<StaffMfaChallenge>(json))!;
        Assert.False(second.EnrollmentRequired);
        var failure = await client.PostAsJsonAsync("/api/v1/staff-auth/mfa/verify",
            new MfaCodeRequest(second.ChallengeToken, "BADCODE"));
        Assert.Equal(HttpStatusCode.Forbidden, failure.StatusCode);
        var recovered = await client.PostAsJsonAsync("/api/v1/staff-auth/mfa/recovery",
            new MfaRecoveryRequest(second.ChallengeToken, completed.RecoveryCodes[0]));
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        Assert.Equal(9, app.Services.GetRequiredService<SuperAdminMfaStore>().RecoveryCodesRemaining(id));
        var recoverySession = (await recovered.Content.ReadFromJsonAsync<StaffTokenResult>(json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", recoverySession.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        var thirdLogin = await client.PostAsJsonAsync("/api/v1/staff-auth/login", new StaffLoginRequest(email, password));
        var third = (await thirdLogin.Content.ReadFromJsonAsync<StaffMfaChallenge>(json))!;
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v1/staff-auth/mfa/recovery",
            new MfaRecoveryRequest(third.ChallengeToken, completed.RecoveryCodes[0]))).StatusCode);

        using (var scope = app.Services.CreateScope())
        {
            var provisioner = scope.ServiceProvider.GetRequiredService<SuperAdminProvisioner>();
            await provisioner.SetActiveAsync("TEST\\operator", id, false);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", recoverySession.AccessToken);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
            await provisioner.SetActiveAsync("TEST\\operator", id, true);
            await provisioner.ResetMfaAsync("TEST\\operator", id);
        }
        client.DefaultRequestHeaders.Authorization = null;
        var afterReset = await client.PostAsJsonAsync("/api/v1/staff-auth/login", new StaffLoginRequest(email, password));
        Assert.Equal(HttpStatusCode.Accepted, afterReset.StatusCode);
        var resetChallenge = (await afterReset.Content.ReadFromJsonAsync<StaffMfaChallenge>(json))!;
        Assert.True(resetChallenge.EnrollmentRequired);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/staff-auth/mfa/enrollment",
            new MfaChallengeRequest(resetChallenge.ChallengeToken))).StatusCode);
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(
                "/api/v1/staff-auth/mfa/enrollment/confirm",
                new MfaCodeRequest(resetChallenge.ChallengeToken, "BADCODE"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v1/staff-auth/login",
            new StaffLoginRequest(email, password))).StatusCode);
        Assert.Contains(audit.Events, x => x.Action == "superAdmin.initialProvisioned" &&
            x.Resource == "operator:TEST\\operator" && x.OccurredAt != default);
        Assert.Contains(audit.Events, x => x.Action == "superAdmin.mfa.enabled");
        Assert.Contains(audit.Events, x => x.Action == "superAdmin.mfa.verificationFailed");
        Assert.Contains(audit.Events, x => x.Action == "superAdmin.mfa.recoveryUsed");
        Assert.Contains(audit.Events, x => x.Action == "superAdmin.deactivated");
        Assert.Contains(audit.Events, x => x.Action == "superAdmin.mfaReset");
        Assert.DoesNotContain(audit.Events, x => x.Action.Contains(enrollment.AuthenticatorKey) ||
            x.Resource.Contains(completed.RecoveryCodes[0]));
    }

    [Fact]
    public void TotpAcceptsOneTimeStepOnceAndRejectsWrongCodes()
    {
        var store = new SuperAdminMfaStore();
        var id = Guid.NewGuid();
        var secret = store.BeginEnrollment(id);
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var first = TotpAuthenticator.Code(secret, now.ToUnixTimeSeconds() / 30);
        var recoveryHashes = Enumerable.Range(0, 10).Select(_ =>
            StaffRefreshSessions.Hash(StaffRefreshSessions.NewSecret())).ToArray();
        Assert.False(store.ConfirmEnrollment(id, "BADCODE", now, recoveryHashes));
        Assert.True(store.ConfirmEnrollment(id, first, now, recoveryHashes));
        Assert.False(store.VerifyTotp(id, first, now));
        var next = TotpAuthenticator.Code(secret, now.ToUnixTimeSeconds() / 30 + 1);
        Assert.True(store.VerifyTotp(id, next, now.AddSeconds(30)));
        Assert.False(store.VerifyTotp(id, next, now.AddSeconds(30)));
    }

    private sealed class CapturingAudit : IAuditSink
    {
        public List<AuditEvent> Events { get; } = [];
        public Task RecordAsync(AuditEvent auditEvent, CancellationToken ct = default)
        { lock (Events) Events.Add(auditEvent); return Task.CompletedTask; }
    }
}
