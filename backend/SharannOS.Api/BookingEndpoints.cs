using System.Collections.Immutable;
using System.Security.Claims;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Api;

public sealed record CreateCustomerBookingRequest(Guid PropertyId, Guid RoomTypeId, Guid RatePlanId,
    DateOnly CheckIn, DateOnly CheckOut, int RoomQuantity, BookingPaymentMode PaymentMode,
    IReadOnlyList<BookingGuestInput> Guests, string IdempotencyKey);
public sealed record CreateStaffBookingRequest(Guid CustomerId, Guid RoomTypeId, Guid RatePlanId,
    DateOnly CheckIn, DateOnly CheckOut, int RoomQuantity, BookingPaymentMode PaymentMode,
    IReadOnlyList<BookingGuestInput> Guests, string IdempotencyKey);
public sealed record AssignBookingRoomRequest(Guid RoomId);
public sealed record BookingResponse(Guid Id, Guid CustomerId, Guid OrganizationId, Guid PropertyId,
    Guid RoomTypeId, Guid RatePlanId, DateOnly CheckIn, DateOnly CheckOut, int RoomQuantity,
    BookingPaymentMode PaymentMode, BookingStatus Status, Guid InventoryReservationId,
    BookingPriceSnapshot Price, BookingPolicySnapshot Policies,
    ImmutableArray<BookingGuest> Guests, ImmutableArray<BookingNight> Nights);

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this WebApplication app)
    {
        var customer = app.MapGroup("/api/v1/customer/bookings")
            .RequireAuthorization("CustomerOnly").WithTags("Customer bookings");
        customer.MapPost("/", async (CreateCustomerBookingRequest request, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.CreateForCustomerAsync(CustomerUid(http), ToInput(request), ct))))
            .WithName("CreateMyBooking").Produces<BookingResponse>();
        customer.MapGet("/", async (HttpContext http, BookingManagement service, CancellationToken ct) =>
            Results.Ok((await service.ListForCustomerAsync(CustomerUid(http), ct)).Select(ToResponse)))
            .WithName("ListMyBookings").Produces<IReadOnlyList<BookingResponse>>();
        customer.MapGet("/{bookingId:guid}", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.GetForCustomerAsync(CustomerUid(http), bookingId, ct))))
            .WithName("GetMyBooking").Produces<BookingResponse>();
        customer.MapGet("/{bookingId:guid}/history", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok((await service.GetForCustomerAsync(CustomerUid(http), bookingId, ct)).History))
            .WithName("GetMyBookingHistory").Produces<IReadOnlyList<BookingStatusHistory>>();
        customer.MapPost("/{bookingId:guid}/start-online-payment", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.StartOnlineForCustomerAsync(CustomerUid(http), bookingId, ct))))
            .WithSummary("Mark booking pending; no payment is processed in Task 2C")
            .WithName("StartMyOnlinePayment").Produces<BookingResponse>();
        customer.MapPost("/{bookingId:guid}/confirm-pay-at-hotel", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.ConfirmPayAtHotelForCustomerAsync(CustomerUid(http), bookingId, ct))))
            .WithName("ConfirmMyPayAtHotelBooking").Produces<BookingResponse>();
        customer.MapPost("/{bookingId:guid}/cancel", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.CancelForCustomerAsync(CustomerUid(http), bookingId, ct))))
            .WithName("CancelMyBooking").Produces<BookingResponse>();

        var staff = app.MapGroup("/api/v1").RequireAuthorization("StaffOnly").WithTags("Staff bookings");
        staff.MapPost("/properties/{propertyId:guid}/bookings", async (Guid propertyId,
            CreateStaffBookingRequest request, HttpContext http, BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.CreateForStaffAsync(StaffId(http), request.CustomerId,
                ToInput(propertyId, request), ct))))
            .WithName("CreateStaffAssistedBooking").Produces<BookingResponse>();
        staff.MapGet("/properties/{propertyId:guid}/bookings", async (Guid propertyId,
            HttpContext http, BookingManagement service, CancellationToken ct) =>
            Results.Ok((await service.ListForPropertyAsync(StaffId(http), propertyId, ct)).Select(ToResponse)))
            .WithName("ListPropertyBookings").Produces<IReadOnlyList<BookingResponse>>();
        var booking = staff.MapGroup("/bookings/{bookingId:guid}");
        booking.MapGet("/", async (Guid bookingId, HttpContext http, BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.GetForStaffAsync(StaffId(http), bookingId,
                PermissionCodes.BookingRead, ct))))
            .WithName("GetStaffBooking").Produces<BookingResponse>();
        booking.MapGet("/history", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok((await service.GetForStaffAsync(StaffId(http), bookingId,
                PermissionCodes.BookingRead, ct)).History))
            .WithName("GetStaffBookingHistory").Produces<IReadOnlyList<BookingStatusHistory>>();
        booking.MapPost("/start-online-payment", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.StartOnlineForStaffAsync(StaffId(http), bookingId, ct))))
            .WithSummary("Mark booking pending; no payment is processed in Task 2C")
            .WithName("StartStaffOnlinePayment").Produces<BookingResponse>();
        booking.MapPost("/confirm-pay-at-hotel", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.ConfirmPayAtHotelForStaffAsync(StaffId(http), bookingId, ct))))
            .WithName("ConfirmStaffPayAtHotelBooking").Produces<BookingResponse>();
        booking.MapPost("/cancel", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.CancelForStaffAsync(StaffId(http), bookingId, ct))))
            .WithName("CancelStaffBooking").Produces<BookingResponse>();
        booking.MapPost("/room-assignments", async (Guid bookingId, AssignBookingRoomRequest request,
            HttpContext http, BookingManagement service, CancellationToken ct) =>
            Results.Ok(await service.AssignRoomAsync(StaffId(http), bookingId, request.RoomId, ct)))
            .WithName("AssignPhysicalRoom").Produces<RoomAssignment>();
        booking.MapGet("/room-assignments", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetAssignmentsAsync(StaffId(http), bookingId, ct)))
            .WithName("GetBookingRoomAssignments").Produces<IReadOnlyList<RoomAssignment>>();
        booking.MapPost("/check-in", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.CheckInAsync(StaffId(http), bookingId, ct))))
            .WithName("CheckInBooking").Produces<BookingResponse>();
        booking.MapPost("/check-out", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.CheckOutAsync(StaffId(http), bookingId, ct))))
            .WithName("CheckOutBooking").Produces<BookingResponse>();
        booking.MapPost("/complete", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.CompleteAsync(StaffId(http), bookingId, ct))))
            .WithName("CompleteBookingStay").Produces<BookingResponse>();
        booking.MapGet("/stay", async (Guid bookingId, HttpContext http,
            BookingManagement service, CancellationToken ct) =>
            Results.Ok(await service.GetStayAsync(StaffId(http), bookingId, ct)))
            .WithName("GetBookingStay").Produces<StayRecord>();
    }

    private static Guid StaffId(HttpContext http) =>
        Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id : throw new AppException(AppError.Forbidden, "Staff identity is required.");
    private static string CustomerUid(HttpContext http) =>
        http.User.FindFirstValue("firebase_uid")
            ?? throw new AppException(AppError.Forbidden, "Verified customer identity is required.");
    private static CreateBookingInput ToInput(CreateCustomerBookingRequest x) =>
        new(x.PropertyId, x.RoomTypeId, x.RatePlanId, x.CheckIn, x.CheckOut,
            x.RoomQuantity, x.PaymentMode, x.Guests, x.IdempotencyKey);
    private static CreateBookingInput ToInput(Guid propertyId, CreateStaffBookingRequest x) =>
        new(propertyId, x.RoomTypeId, x.RatePlanId, x.CheckIn, x.CheckOut,
            x.RoomQuantity, x.PaymentMode, x.Guests, x.IdempotencyKey);
    private static BookingResponse ToResponse(Booking x) => new(x.Id, x.CustomerId, x.OrganizationId,
        x.PropertyId, x.RoomTypeId, x.RatePlanId, x.CheckInDate, x.CheckOutDate, x.RoomQuantity,
        x.PaymentMode, x.Status, x.InventoryReservationId, x.PriceSnapshot, x.PolicySnapshot,
        x.Guests, x.Nights);
}
