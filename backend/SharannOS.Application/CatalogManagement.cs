using SharannOS.Domain;

namespace SharannOS.Application;

public sealed class CatalogManagement(ITenancyStore tenancy, IPropertyCatalogRepository catalog,
    IInventoryReservationRepository reservations, StaffScopeAuthorizer access)
{
    private async Task<Property> RequireProperty(Guid actorId, Guid propertyId, string permission, CancellationToken ct)
    {
        if (!await access.CanPropertyAsync(actorId, propertyId, permission, ct))
            throw new AppException(AppError.Forbidden, "Property access is denied.");
        return await tenancy.GetPropertyAsync(propertyId, ct)
            ?? throw new AppException(AppError.NotFound, "Property not found.");
    }

    public async Task<PropertyDetails> SaveDetailsAsync(Guid actorId, PropertyDetails details, CancellationToken ct = default)
    {
        await RequireProperty(actorId, details.PropertyId, PermissionCodes.PropertyConfigure, ct);
        await catalog.SaveDetailsAsync(details, ct);
        return details;
    }

    public async Task<PropertyDetails> GetDetailsAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        await RequireProperty(actorId, propertyId, PermissionCodes.PropertyRead, ct);
        return await catalog.GetDetailsAsync(propertyId, ct)
            ?? throw new AppException(AppError.NotFound, "Property details not found.");
    }

    public async Task<PropertyFacility> AddFacilityAsync(Guid actorId, PropertyFacility facility, CancellationToken ct = default)
    {
        await RequireProperty(actorId, facility.PropertyId, PermissionCodes.PropertyConfigure, ct);
        await catalog.AddFacilityAsync(facility, ct);
        return facility;
    }

    public async Task<IReadOnlyList<PropertyFacility>> GetFacilitiesAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        await RequireProperty(actorId, propertyId, PermissionCodes.PropertyRead, ct);
        return await catalog.GetFacilitiesAsync(propertyId, ct);
    }

    public async Task<PropertyMedia> AddMediaAsync(Guid actorId, PropertyMedia media, CancellationToken ct = default)
    {
        await RequireProperty(actorId, media.PropertyId, PermissionCodes.PropertyConfigure, ct);
        await catalog.AddMediaAsync(media, ct);
        return media;
    }

    public async Task<IReadOnlyList<PropertyMedia>> GetMediaAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        await RequireProperty(actorId, propertyId, PermissionCodes.PropertyRead, ct);
        return await catalog.GetMediaAsync(propertyId, ct);
    }

    public async Task<PropertyPolicy> AddPolicyAsync(Guid actorId, PropertyPolicy policy, CancellationToken ct = default)
    {
        await RequireProperty(actorId, policy.PropertyId, PermissionCodes.PropertyConfigure, ct);
        await catalog.AddPolicyAsync(policy, ct);
        return policy;
    }

    public async Task<IReadOnlyList<PropertyPolicy>> GetPoliciesAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        await RequireProperty(actorId, propertyId, PermissionCodes.PropertyRead, ct);
        return await catalog.GetPoliciesAsync(propertyId, ct);
    }

    public async Task<RoomType> AddRoomTypeAsync(Guid actorId, Guid propertyId, string name, int maxOccupancy, CancellationToken ct = default)
    {
        await RequireProperty(actorId, propertyId, PermissionCodes.InventoryManage, ct);
        var roomType = new RoomType(Guid.NewGuid(), propertyId, name, maxOccupancy);
        await catalog.AddRoomTypeAsync(roomType, ct);
        return roomType;
    }

    public async Task<RoomType> GetRoomTypeAsync(Guid actorId, Guid roomTypeId, CancellationToken ct = default)
    {
        var roomType = await catalog.GetRoomTypeAsync(roomTypeId, ct)
            ?? throw new AppException(AppError.NotFound, "Room type not found.");
        await RequireProperty(actorId, roomType.PropertyId, PermissionCodes.InventoryRead, ct);
        return roomType;
    }

    public async Task<Room> AddRoomAsync(Guid actorId, Guid roomTypeId, string number, CancellationToken ct = default)
    {
        var roomType = await catalog.GetRoomTypeAsync(roomTypeId, ct)
            ?? throw new AppException(AppError.NotFound, "Room type not found.");
        await RequireProperty(actorId, roomType.PropertyId, PermissionCodes.InventoryManage, ct);
        if (!roomType.IsActive) throw new AppException(AppError.Invalid, "Room type is inactive.");
        var room = new Room(Guid.NewGuid(), roomType.PropertyId, roomTypeId, number);
        await catalog.AddRoomAsync(room, ct);
        return room;
    }

    public async Task<IReadOnlyList<Room>> GetRoomsAsync(Guid actorId, Guid roomTypeId, CancellationToken ct = default)
    {
        var roomType = await GetRoomTypeAsync(actorId, roomTypeId, ct);
        return await catalog.GetRoomsAsync(roomType.Id, ct);
    }

    public async Task<Room> SetRoomStatusAsync(Guid actorId, Guid roomId, RoomStatus status, CancellationToken ct = default)
    {
        var room = await catalog.GetRoomAsync(roomId, ct) ?? throw new AppException(AppError.NotFound, "Room not found.");
        await RequireProperty(actorId, room.PropertyId, PermissionCodes.InventoryManage, ct);
        await catalog.SetRoomStatusAsync(roomId, status, ct);
        return room;
    }

    public async Task<RoomMaintenanceBlock> AddMaintenanceBlockAsync(Guid actorId, Guid roomId,
        DateOnly start, DateOnly endExclusive, string reason, CancellationToken ct = default)
    {
        var room = await catalog.GetRoomAsync(roomId, ct) ?? throw new AppException(AppError.NotFound, "Room not found.");
        await RequireProperty(actorId, room.PropertyId, PermissionCodes.InventoryManage, ct);
        StayDates.Validate(start, endExclusive);
        var block = new RoomMaintenanceBlock(Guid.NewGuid(), roomId, start, endExclusive, reason);
        await catalog.AddMaintenanceBlockAsync(block, ct);
        return block;
    }

    public async Task<RatePlan> AddRatePlanAsync(Guid actorId, Guid roomTypeId,
        string name, string currencyCode, CancellationToken ct = default)
    {
        var roomType = await catalog.GetRoomTypeAsync(roomTypeId, ct)
            ?? throw new AppException(AppError.NotFound, "Room type not found.");
        await RequireProperty(actorId, roomType.PropertyId, PermissionCodes.PricingManage, ct);
        if (!roomType.IsActive) throw new AppException(AppError.Invalid, "Room type is inactive.");
        var plan = new RatePlan(Guid.NewGuid(), roomType.PropertyId, roomTypeId, name, currencyCode);
        await catalog.AddRatePlanAsync(plan, ct);
        return plan;
    }

    public async Task<NightlyPrice> SaveNightlyPriceAsync(Guid actorId, Guid ratePlanId, DateOnly date,
        decimal baseAmount, CancellationToken ct = default)
    {
        var plan = await catalog.GetRatePlanAsync(ratePlanId, ct)
            ?? throw new AppException(AppError.NotFound, "Rate plan not found.");
        await RequireProperty(actorId, plan.PropertyId, PermissionCodes.PricingManage, ct);
        if (!plan.IsActive || date < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new AppException(AppError.Invalid, "Active rate plan and current or future date are required.");
        var price = new NightlyPrice(ratePlanId, date, baseAmount);
        await catalog.SaveNightlyPriceAsync(price, ct);
        return price;
    }

    public async Task<NightlyPrice> GetNightlyPriceAsync(Guid actorId, Guid ratePlanId, DateOnly date, CancellationToken ct = default)
    {
        var plan = await catalog.GetRatePlanAsync(ratePlanId, ct)
            ?? throw new AppException(AppError.NotFound, "Rate plan not found.");
        await RequireProperty(actorId, plan.PropertyId, PermissionCodes.PricingRead, ct);
        return await catalog.GetNightlyPriceAsync(ratePlanId, date, ct)
            ?? throw new AppException(AppError.NotFound, "Nightly price not found.");
    }

    public async Task<InventoryDay> ConfigureInventoryDayAsync(Guid actorId, Guid roomTypeId, DateOnly date,
        int physicalCapacity, int manualBlocked, CancellationToken ct = default)
    {
        var roomType = await catalog.GetRoomTypeAsync(roomTypeId, ct)
            ?? throw new AppException(AppError.NotFound, "Room type not found.");
        await RequireProperty(actorId, roomType.PropertyId, PermissionCodes.InventoryManage, ct);
        if (!roomType.IsActive || date < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new AppException(AppError.Invalid, "Active room type and current or future date are required.");
        return await catalog.ConfigureInventoryDayAsync(roomTypeId, date, physicalCapacity, manualBlocked, ct);
    }

    public async Task<AvailabilityResult> GetAvailabilityAsync(Guid actorId, Guid roomTypeId,
        DateOnly checkIn, DateOnly checkOut, CancellationToken ct = default)
    {
        var roomType = await catalog.GetRoomTypeAsync(roomTypeId, ct)
            ?? throw new AppException(AppError.NotFound, "Room type not found.");
        await RequireProperty(actorId, roomType.PropertyId, PermissionCodes.InventoryRead, ct);
        StayDates.Validate(checkIn, checkOut);
        return await catalog.GetAvailabilityAsync(roomTypeId, checkIn, checkOut, ct);
    }

    public async Task<AvailabilityResult> GetPublicAvailabilityAsync(Guid roomTypeId, DateOnly checkIn,
        DateOnly checkOut, CancellationToken ct = default)
    {
        var roomType = await catalog.GetRoomTypeAsync(roomTypeId, ct);
        if (roomType?.IsActive != true) throw new AppException(AppError.NotFound, "Availability not found.");
        var property = await tenancy.GetPropertyAsync(roomType.PropertyId, ct);
        if (property?.IsActive != true || property.PublicationStatus != PropertyPublicationStatus.Published ||
            (await tenancy.GetOrganizationAsync(property.OrganizationId, ct))?.IsActive != true)
            throw new AppException(AppError.NotFound, "Availability not found.");
        StayDates.Validate(checkIn, checkOut);
        return await catalog.GetAvailabilityAsync(roomTypeId, checkIn, checkOut, ct);
    }

    public async Task<InventoryReservation> ReserveAsync(Guid actorId, Guid roomTypeId, DateOnly checkIn,
        DateOnly checkOut, int roomQuantity, DateTimeOffset expiresAtUtc, CancellationToken ct = default)
    {
        var roomType = await catalog.GetRoomTypeAsync(roomTypeId, ct)
            ?? throw new AppException(AppError.NotFound, "Room type not found.");
        await RequireProperty(actorId, roomType.PropertyId, PermissionCodes.InventoryManage, ct);
        if (!roomType.IsActive) throw new AppException(AppError.Invalid, "Room type is inactive.");
        StayDates.Validate(checkIn, checkOut);
        return await reservations.ReserveAsync(roomTypeId, checkIn, checkOut, roomQuantity, expiresAtUtc, ct);
    }
}

public sealed class CustomerProfileManagement(ICustomerRepository customers)
{
    public async Task<Customer> RestoreAsync(string verifiedFirebaseUid, string verifiedPhoneNumber,
        CancellationToken ct = default)
    {
        var customer = await customers.GetOrCreateAsync(verifiedFirebaseUid, verifiedPhoneNumber, ct);
        if (customer.Status != CustomerStatus.Active)
            throw new AppException(AppError.Forbidden, "Customer account is not active.");
        return customer;
    }
    public async Task<Customer> GetByFirebaseUidAsync(string verifiedFirebaseUid, CancellationToken ct = default)
    {
        var customer = await customers.GetByFirebaseUidAsync(verifiedFirebaseUid, ct)
            ?? throw new AppException(AppError.NotFound, "Customer profile not found.");
        if (customer.Status != CustomerStatus.Active) throw new AppException(AppError.Forbidden, "Customer account is not active.");
        return customer;
    }

    public async Task<Customer> UpdateDisplayNameAsync(string verifiedFirebaseUid, string displayName, CancellationToken ct = default)
    {
        var customer = await GetByFirebaseUidAsync(verifiedFirebaseUid, ct);
        customer.UpdateDisplayName(displayName);
        await customers.UpdateAsync(customer, ct);
        return customer;
    }
}
