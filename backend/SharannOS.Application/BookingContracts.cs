using SharannOS.Domain;

namespace SharannOS.Application;

public sealed record BookingGuestInput(string Name, bool IsPrimary);
public sealed record CreateBookingInput(Guid PropertyId, Guid RoomTypeId, Guid RatePlanId,
    DateOnly CheckIn, DateOnly CheckOut, int RoomQuantity, BookingPaymentMode PaymentMode,
    IReadOnlyList<BookingGuestInput> Guests, string IdempotencyKey);

public interface IBookingQuoteProvider
{
    Task<BookingPriceSnapshot> QuoteAsync(RatePlan ratePlan, DateOnly checkIn, DateOnly checkOut,
        int roomQuantity, CancellationToken ct = default);
}

public interface IBookingHoldPolicy
{
    DateTimeOffset ExpiresAtUtc();
}

public interface IBookingRepository
{
    Task<Booking?> GetAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Booking>> GetForCustomerAsync(Guid customerId, CancellationToken ct = default);
    Task<IReadOnlyList<Booking>> GetForPropertyAsync(Guid propertyId, CancellationToken ct = default);
    Task<Booking> CreateIdempotentAsync(string scope, string key, string fingerprint,
        Func<Task<Booking>> create, CancellationToken ct = default);
    Task<T> ExecuteLockedAsync<T>(Guid bookingId, Func<Task<T>> action, CancellationToken ct = default);
    Task SaveAsync(Booking booking, CancellationToken ct = default);
}

public interface IPhysicalRoomAssignmentRepository
{
    Task<RoomAssignment> AssignAsync(Booking booking, Guid roomId, CancellationToken ct = default);
    Task<IReadOnlyList<RoomAssignment>> GetForBookingAsync(Guid bookingId, CancellationToken ct = default);
    Task ReleaseForBookingAsync(Guid bookingId, CancellationToken ct = default);
}

public interface IStayRepository
{
    Task<StayRecord?> GetAsync(Guid bookingId, CancellationToken ct = default);
    Task AddAsync(StayRecord stay, CancellationToken ct = default);
    Task SaveAsync(StayRecord stay, CancellationToken ct = default);
}
