using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.SecurityTests;

public sealed class InventoryTests
{
    [Fact]
    public async Task MultiNightConcurrentHoldsCannotOversell()
    {
        var (store, type, _, _) = await SetupRooms(2);
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        await store.ConfigureInventoryDayAsync(type.Id, start, 2, 0);
        await store.ConfigureInventoryDayAsync(type.Id, start.AddDays(1), 2, 0);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            try { return await store.ReserveAsync(type.Id, start, start.AddDays(2), 2, DateTimeOffset.UtcNow.AddMinutes(5)); }
            catch (AppException error) when (error.Error == AppError.Conflict) { return null; }
        }));

        Assert.Single(attempts, x => x is not null);
        var held = await store.GetAvailabilityAsync(type.Id, start, start.AddDays(2));
        Assert.Equal(0, held.AvailableRooms);
        Assert.All(held.Nights, night => Assert.Equal(2, night.Reserved));
        await store.ReleaseAsync(attempts.Single(x => x is not null)!.Id);
        Assert.Equal(2, (await store.GetAvailabilityAsync(type.Id, start, start.AddDays(2))).AvailableRooms);
    }

    [Fact]
    public async Task MissingNightRejectsWholeReservation()
    {
        var (store, type, _, _) = await SetupRooms(1);
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        await store.ConfigureInventoryDayAsync(type.Id, start, 1, 0);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            store.ReserveAsync(type.Id, start, start.AddDays(2), 1, DateTimeOffset.UtcNow.AddMinutes(5)));
        Assert.Equal(AppError.Conflict, error.Error);
        Assert.Equal(1, (await store.GetAvailabilityAsync(type.Id, start, start.AddDays(1))).AvailableRooms);
    }

    [Fact]
    public async Task ExpiredHoldRestoresCapacity()
    {
        var (store, type, _, _) = await SetupRooms(1);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        await store.ConfigureInventoryDayAsync(type.Id, date, 1, 0);
        var hold = await store.ReserveAsync(type.Id, date, date.AddDays(1), 1,
            DateTimeOffset.UtcNow.AddMilliseconds(100));
        await Task.Delay(150);
        Assert.Equal(1, (await store.GetAvailabilityAsync(type.Id, date, date.AddDays(1))).AvailableRooms);
        Assert.Equal(InventoryReservationStatus.Expired, hold.Status);
    }

    [Fact]
    public async Task MaintenanceAndUnavailableRoomReduceSellableCapacity()
    {
        var (store, type, first, second) = await SetupRooms(2);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        await store.ConfigureInventoryDayAsync(type.Id, date, 2, 0);
        await store.AddMaintenanceBlockAsync(new RoomMaintenanceBlock(Guid.NewGuid(), first.Id,
            date, date.AddDays(1), "Maintenance"));
        Assert.Equal(1, (await store.GetAvailabilityAsync(type.Id, date, date.AddDays(1))).AvailableRooms);

        var hold = await store.ReserveAsync(type.Id, date, date.AddDays(1), 1, DateTimeOffset.UtcNow.AddMinutes(5));
        var conflict = await Assert.ThrowsAsync<AppException>(() => store.SetRoomStatusAsync(second.Id, RoomStatus.OutOfService));
        Assert.Equal(AppError.Conflict, conflict.Error);
        await store.ReleaseAsync(hold.Id);
        await store.SetRoomStatusAsync(second.Id, RoomStatus.OutOfService);
        Assert.Equal(0, (await store.GetAvailabilityAsync(type.Id, date, date.AddDays(1))).AvailableRooms);
    }

    [Fact]
    public async Task InvalidDatesPricesAndUnpublishedPublicAvailabilityAreRejected()
    {
        var (store, type, _, _) = await SetupRooms(1);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        Assert.Throws<AppException>(() => StayDates.Validate(date, date));
        Assert.Throws<AppException>(() => StayDates.Validate(date.AddDays(-3), date));
        Assert.Throws<ArgumentException>(() => new NightlyPrice(Guid.NewGuid(), date, -1));
        Assert.Throws<ArgumentException>(() => new NightlyPrice(Guid.NewGuid(), date, 1.234m));
        await Assert.ThrowsAsync<AppException>(() => store.ConfigureInventoryDayAsync(type.Id, date, 2, 0));

        var tenancy = new InMemoryTenancyStore();
        var organization = new Organization(Guid.NewGuid(), "Example");
        var property = new Property(Guid.NewGuid(), organization.Id, "Draft hotel");
        await tenancy.AddOrganizationAsync(organization);
        await tenancy.AddPropertyAsync(property);
        var catalog = new CatalogManagement(tenancy, store, store,
            new StaffScopeAuthorizer(tenancy, new SilentAudit()));
        var draftType = new RoomType(Guid.NewGuid(), property.Id, "King", 2);
        await store.AddRoomTypeAsync(draftType);
        var error = await Assert.ThrowsAsync<AppException>(() => catalog.GetPublicAvailabilityAsync(
            draftType.Id, date, date.AddDays(1)));
        Assert.Equal(AppError.NotFound, error.Error);

        var customer = new Customer(Guid.NewGuid(), "firebase-uid-1", "+919000000000", "Sample");
        await store.AddAsync(customer);
        await Assert.ThrowsAsync<AppException>(() => store.AddAsync(
            new Customer(Guid.NewGuid(), "firebase-uid-1", "+919111111111", "Duplicate")));
        Assert.Throws<ArgumentException>(() => new Customer(Guid.NewGuid(), "another-uid", "9000000000", "Invalid"));
    }

    [Fact]
    public async Task CatalogAvailabilityRequiresAssignedProperty()
    {
        var tenancy = new InMemoryTenancyStore();
        var catalogStore = new InMemoryCatalogStore();
        var organization = new Organization(Guid.NewGuid(), "Example");
        var assignedProperty = new Property(Guid.NewGuid(), organization.Id, "Assigned");
        var otherProperty = new Property(Guid.NewGuid(), organization.Id, "Other");
        await tenancy.AddOrganizationAsync(organization);
        await tenancy.AddPropertyAsync(assignedProperty);
        await tenancy.AddPropertyAsync(otherProperty);
        var manager = new StaffUser(Guid.NewGuid(), "manager@example.test", "Manager");
        tenancy.AddProvisionedStaffUser(manager);
        var membership = new StaffMembership(Guid.NewGuid(), manager.Id, organization.Id, OfficialRole.HotelManager);
        await tenancy.AddMembershipAsync(membership);
        await tenancy.AddAssignmentAsync(new StaffPropertyAssignment(Guid.NewGuid(), membership.Id, assignedProperty.Id));
        var assignedType = new RoomType(Guid.NewGuid(), assignedProperty.Id, "Assigned type", 2);
        var otherType = new RoomType(Guid.NewGuid(), otherProperty.Id, "Other type", 2);
        await catalogStore.AddRoomTypeAsync(assignedType);
        await catalogStore.AddRoomTypeAsync(otherType);
        var service = new CatalogManagement(tenancy, catalogStore, catalogStore,
            new StaffScopeAuthorizer(tenancy, new SilentAudit()));
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);

        Assert.Equal(0, (await service.GetAvailabilityAsync(manager.Id, assignedType.Id,
            start, start.AddDays(1))).AvailableRooms);
        var denied = await Assert.ThrowsAsync<AppException>(() => service.GetAvailabilityAsync(
            manager.Id, otherType.Id, start, start.AddDays(1)));
        Assert.Equal(AppError.Forbidden, denied.Error);
    }

    private static async Task<(InMemoryCatalogStore Store, RoomType Type, Room First, Room Second)> SetupRooms(int count)
    {
        var store = new InMemoryCatalogStore();
        var type = new RoomType(Guid.NewGuid(), Guid.NewGuid(), "King", 2);
        await store.AddRoomTypeAsync(type);
        var first = new Room(Guid.NewGuid(), type.PropertyId, type.Id, "101");
        var second = new Room(Guid.NewGuid(), type.PropertyId, type.Id, "102");
        await store.AddRoomAsync(first);
        if (count > 1) await store.AddRoomAsync(second);
        return (store, type, first, second);
    }

    private sealed class SilentAudit : IAuditSink
    {
        public Task RecordAsync(AuditEvent auditEvent, CancellationToken ct = default) => Task.CompletedTask;
    }
}
