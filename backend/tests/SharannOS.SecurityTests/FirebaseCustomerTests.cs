using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharannOS.Api;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.SecurityTests;

public sealed class FirebaseCustomerTests
{
    [Fact]
    public async Task VerifiedUidRestoresOneProfileAndCannotCrossCustomerBoundary()
    {
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("StaffJwt:Issuer", "customer-tests");
            builder.UseSetting("StaffJwt:Audience", "staff-tests");
            builder.UseSetting("StaffJwt:SigningKey", new string('K', 64));
            builder.UseSetting("Swagger:OpenBrowser", "false");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IFirebaseCustomerTokenVerifier>();
                services.AddSingleton<IFirebaseCustomerTokenVerifier, ControlledVerifier>();
            });
        });
        using var client = app.CreateClient();
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        json.Converters.Add(new JsonStringEnumConverter());
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync("/api/v1/customer/session", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "untrusted");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync("/api/v1/customer/session", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "expired-customer");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync("/api/v1/customer/session", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "verified-a");
        var first = await client.PostAsJsonAsync("/api/v1/customer/session", new { customerId = Guid.NewGuid(), role = "SharannOSSuperAdmin" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var customerA = await first.Content.ReadFromJsonAsync<CustomerSessionResponse>(json);
        Assert.NotNull(customerA);
        Assert.Equal("+15550001111", customerA.PhoneNumber);
        Assert.Equal("FirebasePhone", customerA.AuthenticationProvider);
        var repeat = await client.PostAsync("/api/v1/customer/session", null);
        Assert.Equal(customerA.Id, (await repeat.Content.ReadFromJsonAsync<CustomerSessionResponse>(json))!.Id);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "verified-b");
        var second = await client.PostAsync("/api/v1/customer/session", null);
        var customerB = await second.Content.ReadFromJsonAsync<CustomerSessionResponse>(json);
        Assert.NotNull(customerB);
        Assert.NotEqual(customerA.Id, customerB.Id);
        var update = await client.PatchAsJsonAsync("/api/v1/customer/me", new { displayName = "Customer B" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/customer/bookings/{Guid.NewGuid()}")).StatusCode);
        using var scope = app.Services.CreateScope();
        var profiles = scope.ServiceProvider.GetRequiredService<CustomerProfileManagement>();
        Assert.Equal(customerA.Id, (await profiles.GetByFirebaseUidAsync("uid-a")).Id);
        Assert.Equal(customerB.Id, (await profiles.GetByFirebaseUidAsync("uid-b")).Id);
        Assert.Equal("", (await profiles.GetByFirebaseUidAsync("uid-a")).DisplayName);
        Assert.Equal("Customer B", (await profiles.GetByFirebaseUidAsync("uid-b")).DisplayName);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/staff-auth/me")).StatusCode);
    }

    [Fact]
    public async Task UnconfiguredRealVerifierRejectsArbitraryTokens()
    {
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("StaffJwt:Issuer", "customer-tests");
            builder.UseSetting("StaffJwt:Audience", "staff-tests");
            builder.UseSetting("StaffJwt:SigningKey", new string('K', 64));
            builder.UseSetting("Swagger:OpenBrowser", "false");
        });
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "forged-token");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync("/api/v1/customer/session", null)).StatusCode);
        var swagger = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/swagger/v1/swagger.json");
        Assert.True(swagger.GetProperty("components").GetProperty("securitySchemes")
            .TryGetProperty("FirebaseCustomer", out _));
        var security = swagger.GetProperty("paths").GetProperty("/api/v1/customer/session")
            .GetProperty("post").GetProperty("security");
        Assert.True(security[0].TryGetProperty("FirebaseCustomer", out _), security.GetRawText());
    }

    private sealed class ControlledVerifier : IFirebaseCustomerTokenVerifier
    {
        public Task<VerifiedCustomerIdentity?> VerifyAsync(string token, CancellationToken ct) =>
            Task.FromResult<VerifiedCustomerIdentity?>(token switch
            {
                "verified-a" => new("uid-a", "+15550001111"),
                "verified-b" => new("uid-b", "+15550002222"),
                _ => null
            });
    }
}
