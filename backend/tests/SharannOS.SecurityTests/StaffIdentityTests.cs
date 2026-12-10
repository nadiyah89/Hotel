using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SharannOS.Api;
using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.SecurityTests;

public sealed class StaffIdentityTests
{
    [Fact]
    public async Task LoginJwtScopeRefreshAndLogoutWorkWithoutCustomerAuth()
    {
        var signingKey = StaffRefreshSessions.NewSecret();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("StaffJwt:Issuer", "sharannos-test-issuer");
            builder.UseSetting("StaffJwt:Audience", "sharannos-test-staff");
            builder.UseSetting("StaffJwt:SigningKey", signingKey);
            builder.UseSetting("Swagger:OpenBrowser", "false");
        });
        var organization = new Organization(Guid.NewGuid(), "Test Organization");
        var assigned = new Property(Guid.NewGuid(), organization.Id, "Assigned");
        var unassigned = new Property(Guid.NewGuid(), organization.Id, "Unassigned");
        var staffId = Guid.NewGuid();
        StaffMembership? membership = null;
        const string email = "desk@example.test";
        const string password = "Strong#Password123";
        using (var scope = app.Services.CreateScope())
        {
            var tenancy = (InMemoryTenancyStore)scope.ServiceProvider.GetRequiredService<ITenancyStore>();
            await tenancy.AddOrganizationAsync(organization);
            await tenancy.AddPropertyAsync(assigned);
            await tenancy.AddPropertyAsync(unassigned);
            tenancy.AddProvisionedStaffUser(new StaffUser(staffId, email, "Desk"));
            membership = new StaffMembership(Guid.NewGuid(), staffId, organization.Id, OfficialRole.FrontDesk);
            await tenancy.AddMembershipAsync(membership);
            await tenancy.AddAssignmentAsync(new StaffPropertyAssignment(Guid.NewGuid(), membership.Id, assigned.Id));
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<StaffIdentityUser>>();
            var created = await manager.CreateAsync(new StaffIdentityUser
            {
                Id = staffId, UserName = email, Email = email, DisplayName = "Desk",
                EmailConfirmed = true, LockoutEnabled = true
            }, password);
            Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(x => x.Description)));
            var stored = await manager.FindByIdAsync(staffId.ToString());
            Assert.NotNull(stored);
            Assert.NotEqual(password, stored.PasswordHash);
            Assert.False(string.IsNullOrWhiteSpace(stored.PasswordHash));
            Assert.True(await manager.CheckPasswordAsync(stored, password));
        }
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var swagger = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        Assert.True(swagger.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _));
        Assert.Contains("property.submitApproval", swagger.GetProperty("paths")
            .GetProperty("/api/v1/properties/{propertyId}/submit-approval")
            .GetProperty("post").GetProperty("description").GetString());
        Assert.Equal(0, swagger.GetProperty("paths").GetProperty("/api/v1/staff-auth/login")
            .GetProperty("post").GetProperty("security").GetArrayLength());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/customer/me")).StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/staff-auth/login", new StaffLoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        json.Converters.Add(new JsonStringEnumConverter());
        var result = await login.Content.ReadFromJsonAsync<StaffTokenResult>(json);
        Assert.NotNull(result);
        Assert.Equal(staffId, result.Profile.Id);
        Assert.Single(result.Profile.Memberships);
        Assert.Equal(assigned.Id, Assert.Single(result.Profile.Memberships[0].PropertyIds));
        Assert.DoesNotContain("PasswordHash", await login.Content.ReadAsStringAsync());

        var tokenHandler = new JwtSecurityTokenHandler();
        var tokenSettings = app.Services.GetRequiredService<StaffTokens>();
        tokenHandler.ValidateToken(result.AccessToken, tokenSettings.ValidationParameters(), out _);
        var wrongAudience = tokenSettings.ValidationParameters();
        wrongAudience.ValidAudience = "wrong-audience";
        Assert.ThrowsAny<SecurityTokenException>(() => tokenHandler.ValidateToken(result.AccessToken,
            wrongAudience, out _));
        Assert.True(result.ExpiresAtUtc <= DateTimeOffset.UtcNow.AddMinutes(6));
        var expired = new JwtSecurityToken(tokenSettings.Issuer, tokenSettings.Audience,
            [new Claim(ClaimTypes.NameIdentifier, staffId.ToString())],
            DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddMinutes(-5),
            new SigningCredentials(tokenSettings.ValidationKey, SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            tokenHandler.WriteToken(expired));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/properties/{assigned.Id}/policies")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/properties/{unassigned.Id}/policies")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(
            $"/api/v1/properties/{assigned.Id}/submit-approval", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(
            $"/api/v1/organizations/{organization.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/customer/me")).StatusCode);

        var csrf = login.Headers.GetValues("Set-Cookie")
            .Single(x => x.StartsWith("sharannos_staff_csrf=", StringComparison.Ordinal))
            .Split(';')[0].Split('=', 2)[1];
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), x =>
            x.StartsWith("sharannos_staff_refresh=") && x.Contains("httponly", StringComparison.OrdinalIgnoreCase) &&
            x.Contains("secure", StringComparison.OrdinalIgnoreCase));
        var deniedRefresh = await client.PostAsync("/api/v1/staff-auth/refresh", null);
        Assert.Equal(HttpStatusCode.Forbidden, deniedRefresh.StatusCode);
        client.DefaultRequestHeaders.Add("X-CSRF-Token", csrf);
        var refresh = await client.PostAsync("/api/v1/staff-auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var rotated = await refresh.Content.ReadFromJsonAsync<StaffTokenResult>(json);
        Assert.NotNull(rotated);
        Assert.NotEqual(result.AccessToken, rotated.AccessToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", rotated.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
        membership!.Deactivate();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
        for (var n = 0; n < 5; n++)
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v1/staff-auth/login",
                new StaffLoginRequest(email, "Wrong#Password123"))).StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<StaffIdentityUser>>();
            Assert.True(await manager.IsLockedOutAsync((await manager.FindByIdAsync(staffId.ToString()))!));
        }
        var logout = await client.PostAsync("/api/v1/staff-auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
    }

    [Fact]
    public void RefreshReplayRevokesWholeSessionAndStoresOnlyHashes()
    {
        var sessions = new StaffRefreshSessions();
        var staffId = Guid.NewGuid();
        var oldSecret = StaffRefreshSessions.NewSecret();
        var csrf = StaffRefreshSessions.NewSecret(32);
        var newSecret = StaffRefreshSessions.NewSecret();
        var sessionId = sessions.Create(staffId, StaffRefreshSessions.Hash(oldSecret),
            StaffRefreshSessions.Hash(csrf), DateTimeOffset.UtcNow.AddDays(1));
        Assert.True(sessions.IsActive(staffId, sessionId));
        Assert.Equal(RefreshRotationStatus.Success, sessions.Rotate(StaffRefreshSessions.Hash(oldSecret),
            StaffRefreshSessions.Hash(csrf), StaffRefreshSessions.Hash(newSecret),
            DateTimeOffset.UtcNow.AddDays(1)).Status);
        Assert.Equal(RefreshRotationStatus.Invalid, sessions.Rotate(StaffRefreshSessions.Hash(oldSecret),
            StaffRefreshSessions.Hash("wrong-csrf"), StaffRefreshSessions.Hash(StaffRefreshSessions.NewSecret()),
            DateTimeOffset.UtcNow.AddDays(1)).Status);
        Assert.True(sessions.IsActive(staffId, sessionId));
        Assert.Equal(RefreshRotationStatus.Reused, sessions.Rotate(StaffRefreshSessions.Hash(oldSecret),
            StaffRefreshSessions.Hash(csrf), StaffRefreshSessions.Hash(StaffRefreshSessions.NewSecret()),
            DateTimeOffset.UtcNow.AddDays(1)).Status);
        Assert.False(sessions.IsActive(staffId, sessionId));
        Assert.False(sessions.RevokeByToken(StaffRefreshSessions.Hash("unknown"), StaffRefreshSessions.Hash(csrf)));
    }
}
