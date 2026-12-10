using System.Security.Claims;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Api;

public sealed record CustomerSessionResponse(Guid Id, string PhoneNumber, string DisplayName,
    CustomerStatus Status, string AuthenticationProvider);

public static class CustomerSessionEndpoints
{
    public static void MapCustomerSessionEndpoints(this WebApplication app)
    {
        app.MapPost("/api/v1/customer/session", async (HttpContext http,
            CustomerProfileManagement profiles, CancellationToken ct) =>
        {
            var uid = http.User.FindFirstValue("firebase_uid")
                ?? throw new AppException(AppError.Forbidden, "Verified Firebase UID required.");
            var phone = http.User.FindFirstValue("verified_phone_number")
                ?? throw new AppException(AppError.Forbidden, "Verified Firebase phone required.");
            var customer = await profiles.RestoreAsync(uid, phone, ct);
            return Results.Ok(new CustomerSessionResponse(customer.Id, customer.PhoneNumber,
                customer.DisplayName, customer.Status, "FirebasePhone"));
        }).RequireAuthorization("CustomerOnly").WithTags("Customer authentication")
          .WithName("RestoreCustomerSession").WithSummary("Restore or create a customer from a verified Firebase phone ID token")
          .Produces<CustomerSessionResponse>().ProducesProblem(StatusCodes.Status401Unauthorized)
          .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}
