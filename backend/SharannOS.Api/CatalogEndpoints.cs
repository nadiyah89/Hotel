using System.Security.Claims;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Api;

public sealed record SavePropertyDetailsRequest(string Description, string Address, string City,
    string CountryCode, string TimeZoneId);
public sealed record AddFacilityRequest(string Code, string Name);
public sealed record AddMediaRequest(PropertyMediaKind Kind, string Uri, string AltText, int SortOrder);
public sealed record AddPolicyRequest(PropertyPolicyKind Kind, string Text, DateOnly EffectiveFrom);
public sealed record AddRoomTypeRequest(string Name, int MaxOccupancy);
public sealed record AddRoomRequest(string Number);
public sealed record SetRoomStatusRequest(RoomStatus Status);
public sealed record AddMaintenanceBlockRequest(DateOnly StartDate, DateOnly EndDateExclusive, string Reason);
public sealed record AddRatePlanRequest(string Name, string CurrencyCode);
public sealed record SaveNightlyPriceRequest(decimal BaseAmount);
public sealed record ConfigureInventoryDayRequest(int PhysicalCapacity, int ManualBlocked);
public sealed record CustomerProfileResponse(Guid Id, string PhoneNumber, string DisplayName, CustomerStatus Status);
public sealed record UpdateCustomerProfileRequest(string DisplayName);

public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this WebApplication app)
    {
        var staff = app.MapGroup("/api/v1").RequireAuthorization("StaffOnly");
        var properties = staff.MapGroup("/properties/{propertyId:guid}").WithTags("Property catalog");

        properties.MapPut("/details", async (Guid propertyId, SavePropertyDetailsRequest request, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.SaveDetailsAsync(ActorId(http), new PropertyDetails(propertyId,
                request.Description, request.Address, request.City, request.CountryCode, request.TimeZoneId), ct)))
            .WithName("SavePropertyDetails").Produces<PropertyDetails>();
        properties.MapGet("/details", async (Guid propertyId, HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetDetailsAsync(ActorId(http), propertyId, ct)))
            .WithName("GetPropertyDetails").Produces<PropertyDetails>();
        properties.MapPost("/facilities", async (Guid propertyId, AddFacilityRequest request, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.AddFacilityAsync(ActorId(http),
                new PropertyFacility(Guid.NewGuid(), propertyId, request.Code, request.Name), ct)))
            .WithName("AddPropertyFacility").Produces<PropertyFacility>();
        properties.MapGet("/facilities", async (Guid propertyId, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetFacilitiesAsync(ActorId(http), propertyId, ct)))
            .WithName("GetPropertyFacilities").Produces<IReadOnlyList<PropertyFacility>>();
        properties.MapPost("/media", async (Guid propertyId, AddMediaRequest request, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.AddMediaAsync(ActorId(http),
                new PropertyMedia(Guid.NewGuid(), propertyId, request.Kind, request.Uri, request.AltText, request.SortOrder), ct)))
            .WithName("AddPropertyMediaMetadata").Produces<PropertyMedia>();
        properties.MapGet("/media", async (Guid propertyId, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetMediaAsync(ActorId(http), propertyId, ct)))
            .WithName("GetPropertyMediaMetadata").Produces<IReadOnlyList<PropertyMedia>>();
        properties.MapPost("/policies", async (Guid propertyId, AddPolicyRequest request, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.AddPolicyAsync(ActorId(http),
                new PropertyPolicy(Guid.NewGuid(), propertyId, request.Kind, request.Text, request.EffectiveFrom), ct)))
            .WithName("AddPropertyPolicy").Produces<PropertyPolicy>();
        properties.MapGet("/policies", async (Guid propertyId, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetPoliciesAsync(ActorId(http), propertyId, ct)))
            .WithName("GetPropertyPolicies").Produces<IReadOnlyList<PropertyPolicy>>();
        properties.MapPost("/room-types", async (Guid propertyId, AddRoomTypeRequest request, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.AddRoomTypeAsync(ActorId(http), propertyId, request.Name, request.MaxOccupancy, ct)))
            .WithTags("Rooms and inventory").WithName("AddRoomType").Produces<RoomType>();

        var types = staff.MapGroup("/room-types/{roomTypeId:guid}").WithTags("Rooms and inventory");
        types.MapGet("/", async (Guid roomTypeId, HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetRoomTypeAsync(ActorId(http), roomTypeId, ct)))
            .WithName("GetRoomType").Produces<RoomType>();
        types.MapPost("/rooms", async (Guid roomTypeId, AddRoomRequest request, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.AddRoomAsync(ActorId(http), roomTypeId, request.Number, ct)))
            .WithName("AddPhysicalRoom").Produces<Room>();
        types.MapGet("/rooms", async (Guid roomTypeId, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetRoomsAsync(ActorId(http), roomTypeId, ct)))
            .WithName("GetPhysicalRooms").Produces<IReadOnlyList<Room>>();
        types.MapPost("/rate-plans", async (Guid roomTypeId, AddRatePlanRequest request, HttpContext http,
            CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.AddRatePlanAsync(ActorId(http), roomTypeId, request.Name, request.CurrencyCode, ct)))
            .WithTags("Pricing").WithName("AddRatePlan").Produces<RatePlan>();
        types.MapPut("/inventory/{date}", async (Guid roomTypeId, DateOnly date,
            ConfigureInventoryDayRequest request, HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.ConfigureInventoryDayAsync(ActorId(http), roomTypeId, date,
                request.PhysicalCapacity, request.ManualBlocked, ct)))
            .WithName("ConfigureInventoryDay").Produces<InventoryDay>();
        types.MapGet("/availability", async (Guid roomTypeId, DateOnly checkIn, DateOnly checkOut,
            HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetAvailabilityAsync(ActorId(http), roomTypeId, checkIn, checkOut, ct)))
            .WithName("GetStaffAvailability").Produces<AvailabilityResult>();

        staff.MapPut("/rooms/{roomId:guid}/status", async (Guid roomId, SetRoomStatusRequest request,
            HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.SetRoomStatusAsync(ActorId(http), roomId, request.Status, ct)))
            .WithTags("Rooms and inventory").WithName("SetPhysicalRoomStatus").Produces<Room>();
        staff.MapPost("/rooms/{roomId:guid}/maintenance-blocks", async (Guid roomId,
            AddMaintenanceBlockRequest request, HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.AddMaintenanceBlockAsync(ActorId(http), roomId,
                request.StartDate, request.EndDateExclusive, request.Reason, ct)))
            .WithTags("Rooms and inventory").WithName("AddRoomMaintenanceBlock").Produces<RoomMaintenanceBlock>();
        staff.MapPut("/rate-plans/{ratePlanId:guid}/nightly-prices/{date}", async (Guid ratePlanId,
            DateOnly date, SaveNightlyPriceRequest request, HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.SaveNightlyPriceAsync(ActorId(http), ratePlanId, date, request.BaseAmount, ct)))
            .WithTags("Pricing").WithName("SaveNightlyPrice").Produces<NightlyPrice>();
        staff.MapGet("/rate-plans/{ratePlanId:guid}/nightly-prices/{date}", async (Guid ratePlanId,
            DateOnly date, HttpContext http, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetNightlyPriceAsync(ActorId(http), ratePlanId, date, ct)))
            .WithTags("Pricing").WithName("GetNightlyPrice").Produces<NightlyPrice>();

        app.MapGet("/api/v1/discovery/room-types/{roomTypeId:guid}/availability", async (Guid roomTypeId,
            DateOnly checkIn, DateOnly checkOut, CatalogManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetPublicAvailabilityAsync(roomTypeId, checkIn, checkOut, ct)))
            .AllowAnonymous().WithTags("Public availability").WithName("GetPublicAvailability")
            .Produces<AvailabilityResult>().ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/api/v1/customer/me", async (HttpContext http, CustomerProfileManagement service,
            CancellationToken ct) =>
        {
            var uid = http.User.FindFirstValue("firebase_uid")
                ?? throw new AppException(AppError.Forbidden, "Verified customer identity is required.");
            var customer = await service.GetByFirebaseUidAsync(uid, ct);
            return Results.Ok(new CustomerProfileResponse(customer.Id, customer.PhoneNumber,
                customer.DisplayName, customer.Status));
        }).RequireAuthorization("CustomerOnly").WithTags("Customer profile").WithName("GetMyCustomerProfile")
          .Produces<CustomerProfileResponse>().ProducesProblem(StatusCodes.Status401Unauthorized);
        app.MapPatch("/api/v1/customer/me", async (UpdateCustomerProfileRequest request, HttpContext http,
            CustomerProfileManagement service, CancellationToken ct) =>
        {
            var uid = http.User.FindFirstValue("firebase_uid")
                ?? throw new AppException(AppError.Forbidden, "Verified customer identity is required.");
            var customer = await service.UpdateDisplayNameAsync(uid, request.DisplayName, ct);
            return Results.Ok(new CustomerProfileResponse(customer.Id, customer.PhoneNumber,
                customer.DisplayName, customer.Status));
        }).RequireAuthorization("CustomerOnly").WithTags("Customer profile").WithName("UpdateMyCustomerProfile")
          .Produces<CustomerProfileResponse>().ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    private static Guid ActorId(HttpContext http) =>
        Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id : throw new AppException(AppError.Forbidden, "An authenticated staff user is required.");
}
