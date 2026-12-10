using SharannOS.Domain;

namespace SharannOS.Application;

public interface ICustomerRepository
{
    Task<Customer?> GetByFirebaseUidAsync(string firebaseUid, CancellationToken ct = default);
    Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Customer> GetOrCreateAsync(string verifiedFirebaseUid, string verifiedPhoneNumber, CancellationToken ct = default);
    Task AddAsync(Customer customer, CancellationToken ct = default);
    Task UpdateAsync(Customer customer, CancellationToken ct = default);
}

public sealed record AvailabilityNight(DateOnly Date, int Sellable, int Reserved, int Available);
public sealed record AvailabilityResult(Guid RoomTypeId, DateOnly CheckIn, DateOnly CheckOut,
    int AvailableRooms, IReadOnlyList<AvailabilityNight> Nights);

public interface IPropertyCatalogRepository
{
    Task<PropertyDetails?> GetDetailsAsync(Guid propertyId, CancellationToken ct = default);
    Task SaveDetailsAsync(PropertyDetails details, CancellationToken ct = default);
    Task AddFacilityAsync(PropertyFacility facility, CancellationToken ct = default);
    Task<IReadOnlyList<PropertyFacility>> GetFacilitiesAsync(Guid propertyId, CancellationToken ct = default);
    Task AddMediaAsync(PropertyMedia media, CancellationToken ct = default);
    Task<IReadOnlyList<PropertyMedia>> GetMediaAsync(Guid propertyId, CancellationToken ct = default);
    Task AddPolicyAsync(PropertyPolicy policy, CancellationToken ct = default);
    Task<IReadOnlyList<PropertyPolicy>> GetPoliciesAsync(Guid propertyId, CancellationToken ct = default);
    Task<RoomType?> GetRoomTypeAsync(Guid id, CancellationToken ct = default);
    Task AddRoomTypeAsync(RoomType roomType, CancellationToken ct = default);
    Task<Room?> GetRoomAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<RoomMaintenanceBlock>> GetMaintenanceBlocksAsync(Guid roomId, CancellationToken ct = default);
    Task AddRoomAsync(Room room, CancellationToken ct = default);
    Task<IReadOnlyList<Room>> GetRoomsAsync(Guid roomTypeId, CancellationToken ct = default);
    Task SetRoomStatusAsync(Guid roomId, RoomStatus status, CancellationToken ct = default);
    Task AddMaintenanceBlockAsync(RoomMaintenanceBlock block, CancellationToken ct = default);
    Task<RatePlan?> GetRatePlanAsync(Guid id, CancellationToken ct = default);
    Task AddRatePlanAsync(RatePlan ratePlan, CancellationToken ct = default);
    Task SaveNightlyPriceAsync(NightlyPrice price, CancellationToken ct = default);
    Task<NightlyPrice?> GetNightlyPriceAsync(Guid ratePlanId, DateOnly date, CancellationToken ct = default);
    Task<InventoryDay> ConfigureInventoryDayAsync(Guid roomTypeId, DateOnly date, int physicalCapacity,
        int manualBlocked, CancellationToken ct = default);
    Task<AvailabilityResult> GetAvailabilityAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut,
        CancellationToken ct = default);
}

// This contract is intentionally separate from booking; a later booking use case owns the hold.
public interface IInventoryReservationRepository
{
    Task<InventoryReservation> ReserveAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut,
        int roomQuantity, DateTimeOffset expiresAtUtc, CancellationToken ct = default);
    Task ReleaseAsync(Guid reservationId, CancellationToken ct = default);
    Task<InventoryReservation?> GetAsync(Guid reservationId, CancellationToken ct = default);
    Task CommitAsync(Guid reservationId, CancellationToken ct = default);
}

public static class StayDates
{
    public static void Validate(DateOnly checkIn, DateOnly checkOut)
    {
        if (checkIn == default || checkOut <= checkIn || checkIn < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new AppException(AppError.Invalid, "Check-in must not be in the past and check-out must follow check-in.");
    }
}
