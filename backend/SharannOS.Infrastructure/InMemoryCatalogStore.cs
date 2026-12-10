using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Infrastructure;

// Temporary adapter. A single gate keeps every date in a multi-night hold consistent.
public sealed class InMemoryCatalogStore : ICustomerRepository, IPropertyCatalogRepository,
    IInventoryReservationRepository, IPhysicalRoomAssignmentRepository
{
    private readonly object gate = new();
    private readonly Dictionary<string, Customer> customersByUid = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, PropertyDetails> details = [];
    private readonly Dictionary<Guid, PropertyFacility> facilities = [];
    private readonly Dictionary<Guid, PropertyMedia> media = [];
    private readonly Dictionary<Guid, PropertyPolicy> policies = [];
    private readonly Dictionary<Guid, RoomType> roomTypes = [];
    private readonly Dictionary<Guid, Room> rooms = [];
    private readonly Dictionary<Guid, RoomMaintenanceBlock> maintenance = [];
    private readonly Dictionary<Guid, RatePlan> ratePlans = [];
    private readonly Dictionary<(Guid, DateOnly), NightlyPrice> nightlyPrices = [];
    private readonly Dictionary<(Guid, DateOnly), InventoryDay> inventory = [];
    private readonly Dictionary<Guid, InventoryReservation> reservations = [];
    private readonly Dictionary<Guid, RoomAssignment> roomAssignments = [];

    public Task<Customer?> GetByFirebaseUidAsync(string firebaseUid, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(customersByUid.GetValueOrDefault(firebaseUid));
    }

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(customersByUid.Values.FirstOrDefault(x => x.Id == id));
    }

    public Task<Customer> GetOrCreateAsync(string verifiedFirebaseUid, string verifiedPhoneNumber, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (customersByUid.TryGetValue(verifiedFirebaseUid, out var existing))
            {
                if (existing.Status == CustomerStatus.Active)
                    existing.UpdateVerifiedPhoneNumber(verifiedPhoneNumber);
                return Task.FromResult(existing);
            }
            var customer = new Customer(Guid.NewGuid(), verifiedFirebaseUid, verifiedPhoneNumber, "");
            customersByUid.Add(customer.FirebaseUid, customer);
            return Task.FromResult(customer);
        }
    }

    public Task AddAsync(Customer customer, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!customersByUid.TryAdd(customer.FirebaseUid, customer))
                throw new AppException(AppError.Conflict, "Firebase UID already has a customer profile.");
            return Task.CompletedTask;
        }
    }

    public Task UpdateAsync(Customer customer, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!customersByUid.TryGetValue(customer.FirebaseUid, out var existing) || existing.Id != customer.Id)
                throw new AppException(AppError.NotFound, "Customer profile not found.");
            customersByUid[customer.FirebaseUid] = customer;
            return Task.CompletedTask;
        }
    }

    public Task<PropertyDetails?> GetDetailsAsync(Guid propertyId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(details.GetValueOrDefault(propertyId));
    }

    public Task SaveDetailsAsync(PropertyDetails value, CancellationToken ct = default)
    {
        lock (gate) { details[value.PropertyId] = value; return Task.CompletedTask; }
    }

    public Task AddFacilityAsync(PropertyFacility value, CancellationToken ct = default)
    {
        lock (gate) { Add(facilities, value.Id, value); return Task.CompletedTask; }
    }

    public Task<IReadOnlyList<PropertyFacility>> GetFacilitiesAsync(Guid propertyId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<PropertyFacility>>(facilities.Values.Where(x => x.PropertyId == propertyId).ToArray());
    }

    public Task AddMediaAsync(PropertyMedia value, CancellationToken ct = default)
    {
        lock (gate) { Add(media, value.Id, value); return Task.CompletedTask; }
    }

    public Task<IReadOnlyList<PropertyMedia>> GetMediaAsync(Guid propertyId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<PropertyMedia>>(media.Values.Where(x => x.PropertyId == propertyId).OrderBy(x => x.SortOrder).ToArray());
    }

    public Task AddPolicyAsync(PropertyPolicy value, CancellationToken ct = default)
    {
        lock (gate) { Add(policies, value.Id, value); return Task.CompletedTask; }
    }

    public Task<IReadOnlyList<PropertyPolicy>> GetPoliciesAsync(Guid propertyId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<PropertyPolicy>>(policies.Values.Where(x => x.PropertyId == propertyId).ToArray());
    }

    public Task<RoomType?> GetRoomTypeAsync(Guid id, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(roomTypes.GetValueOrDefault(id));
    }

    public Task AddRoomTypeAsync(RoomType value, CancellationToken ct = default)
    {
        lock (gate) { Add(roomTypes, value.Id, value); return Task.CompletedTask; }
    }

    public Task<Room?> GetRoomAsync(Guid id, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(rooms.GetValueOrDefault(id));
    }

    public Task<IReadOnlyList<RoomMaintenanceBlock>> GetMaintenanceBlocksAsync(Guid roomId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<RoomMaintenanceBlock>>(maintenance.Values.Where(x => x.RoomId == roomId).ToArray());
    }

    public Task AddRoomAsync(Room value, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!roomTypes.TryGetValue(value.RoomTypeId, out var roomType) || roomType.PropertyId != value.PropertyId)
                throw new AppException(AppError.Invalid, "Room type and room must belong to the same property.");
            if (rooms.Values.Any(r => r.PropertyId == value.PropertyId &&
                string.Equals(r.Number, value.Number, StringComparison.OrdinalIgnoreCase)))
                throw new AppException(AppError.Conflict, "Room number already exists at this property.");
            Add(rooms, value.Id, value);
            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<Room>> GetRoomsAsync(Guid roomTypeId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<Room>>(rooms.Values.Where(x => x.RoomTypeId == roomTypeId).ToArray());
    }

    public Task SetRoomStatusAsync(Guid roomId, RoomStatus status, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!rooms.TryGetValue(roomId, out var room)) throw new AppException(AppError.NotFound, "Room not found.");
            if (!Enum.IsDefined(status)) throw new AppException(AppError.Invalid, "Invalid room status.");
            if (status != RoomStatus.Available && roomAssignments.Values.Any(a => a.RoomId == roomId &&
                a.Status == RoomAssignmentStatus.Active && a.CheckOut > DateOnly.FromDateTime(DateTime.UtcNow)))
                throw new AppException(AppError.Conflict, "An active room assignment overlaps this status change.");
            var updates = new List<(InventoryDay Day, int Capacity, int MaintenanceBlocked)>();
            foreach (var day in inventory.Values.Where(d => d.RoomTypeId == room.RoomTypeId))
            {
                var active = ActiveRooms(room.RoomTypeId, roomId, status);
                var capacity = Math.Min(day.PhysicalCapacity, active.Length);
                var blocked = EffectiveMaintenanceBlocked(capacity, active, day.Date);
                CheckReconfiguration(day, capacity, blocked);
                updates.Add((day, capacity, blocked));
            }
            room.SetStatus(status);
            foreach (var update in updates)
                update.Day.Configure(update.Capacity, update.Day.ManualBlocked, update.MaintenanceBlocked);
            return Task.CompletedTask;
        }
    }

    public Task AddMaintenanceBlockAsync(RoomMaintenanceBlock block, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!rooms.TryGetValue(block.RoomId, out var room)) throw new AppException(AppError.NotFound, "Room not found.");
            if (maintenance.ContainsKey(block.Id)) throw new AppException(AppError.Conflict, "Maintenance block exists.");
            if (roomAssignments.Values.Any(a => a.RoomId == block.RoomId &&
                a.Status == RoomAssignmentStatus.Active && a.Overlaps(block.StartDate, block.EndDateExclusive)))
                throw new AppException(AppError.Conflict, "Maintenance overlaps an assigned stay.");
            var updates = new List<(InventoryDay Day, int MaintenanceBlocked)>();
            foreach (var day in inventory.Values.Where(d => d.RoomTypeId == room.RoomTypeId && block.Covers(d.Date)))
            {
                var active = ActiveRooms(room.RoomTypeId);
                var blocked = EffectiveMaintenanceBlocked(day.PhysicalCapacity, active, day.Date, block);
                CheckReconfiguration(day, day.PhysicalCapacity, blocked);
                updates.Add((day, blocked));
            }
            maintenance.Add(block.Id, block);
            foreach (var update in updates)
                update.Day.Configure(update.Day.PhysicalCapacity, update.Day.ManualBlocked, update.MaintenanceBlocked);
            return Task.CompletedTask;
        }
    }

    public Task<RatePlan?> GetRatePlanAsync(Guid id, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(ratePlans.GetValueOrDefault(id));
    }

    public Task AddRatePlanAsync(RatePlan value, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!roomTypes.TryGetValue(value.RoomTypeId, out var roomType) || roomType.PropertyId != value.PropertyId)
                throw new AppException(AppError.Invalid, "Rate plan and room type must belong to the same property.");
            Add(ratePlans, value.Id, value);
            return Task.CompletedTask;
        }
    }

    public Task SaveNightlyPriceAsync(NightlyPrice value, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!ratePlans.ContainsKey(value.RatePlanId)) throw new AppException(AppError.NotFound, "Rate plan not found.");
            nightlyPrices[(value.RatePlanId, value.Date)] = value;
            return Task.CompletedTask;
        }
    }

    public Task<NightlyPrice?> GetNightlyPriceAsync(Guid ratePlanId, DateOnly date, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(nightlyPrices.GetValueOrDefault((ratePlanId, date)));
    }

    public Task<InventoryDay> ConfigureInventoryDayAsync(Guid roomTypeId, DateOnly date, int physicalCapacity,
        int manualBlocked, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!roomTypes.TryGetValue(roomTypeId, out var type) || !type.IsActive)
                throw new AppException(AppError.NotFound, "Active room type not found.");
            var active = ActiveRooms(roomTypeId);
            if (physicalCapacity < 0 || physicalCapacity > active.Length)
                throw new AppException(AppError.Invalid, "Inventory capacity cannot exceed available physical rooms.");
            var maintenanceBlocked = EffectiveMaintenanceBlocked(physicalCapacity, active, date);
            if (inventory.TryGetValue((roomTypeId, date), out var existing))
            {
                existing.Configure(physicalCapacity, manualBlocked, maintenanceBlocked);
                return Task.FromResult(existing);
            }
            var day = new InventoryDay(roomTypeId, date, physicalCapacity, manualBlocked, maintenanceBlocked);
            inventory.Add((roomTypeId, date), day);
            return Task.FromResult(day);
        }
    }

    public Task<AvailabilityResult> GetAvailabilityAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut,
        CancellationToken ct = default)
    {
        StayDates.Validate(checkIn, checkOut);
        lock (gate)
        {
            SweepExpired();
            var nights = Days(checkIn, checkOut).Select(date =>
            {
                inventory.TryGetValue((roomTypeId, date), out var day);
                return new AvailabilityNight(date, day?.SellableCapacity ?? 0,
                    day?.ReservedQuantity ?? 0, day?.AvailableQuantity ?? 0);
            }).ToArray();
            return Task.FromResult(new AvailabilityResult(roomTypeId, checkIn, checkOut,
                nights.Min(n => n.Available), nights));
        }
    }

    public Task<InventoryReservation> ReserveAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut,
        int roomQuantity, DateTimeOffset expiresAtUtc, CancellationToken ct = default)
    {
        StayDates.Validate(checkIn, checkOut);
        if (roomQuantity <= 0 || expiresAtUtc <= DateTimeOffset.UtcNow)
            throw new AppException(AppError.Invalid, "Positive room quantity and future expiry are required.");
        lock (gate)
        {
            SweepExpired();
            if (!roomTypes.TryGetValue(roomTypeId, out var type) || !type.IsActive)
                throw new AppException(AppError.NotFound, "Active room type not found.");
            var days = Days(checkIn, checkOut).Select(date =>
                inventory.GetValueOrDefault((roomTypeId, date))).ToArray();
            if (days.Any(day => day is null || day.AvailableQuantity < roomQuantity))
                throw new AppException(AppError.Conflict, "Insufficient room-type capacity for every night.");
            var reservation = new InventoryReservation(Guid.NewGuid(), roomTypeId, checkIn, checkOut,
                roomQuantity, expiresAtUtc);
            foreach (var day in days) day!.TryReserve(roomQuantity);
            reservations.Add(reservation.Id, reservation);
            return Task.FromResult(reservation);
        }
    }

    public Task ReleaseAsync(Guid reservationId, CancellationToken ct = default)
    {
        lock (gate)
        {
            SweepExpired();
            if (!reservations.TryGetValue(reservationId, out var reservation))
                throw new AppException(AppError.NotFound, "Inventory reservation not found.");
            if (reservation.Status is InventoryReservationStatus.Active or InventoryReservationStatus.Committed)
            {
                ReleaseDays(reservation);
                reservation.Release();
            }
            return Task.CompletedTask;
        }
    }

    public Task<InventoryReservation?> GetAsync(Guid reservationId, CancellationToken ct = default)
    {
        lock (gate)
        {
            SweepExpired();
            return Task.FromResult(reservations.GetValueOrDefault(reservationId));
        }
    }

    public Task CommitAsync(Guid reservationId, CancellationToken ct = default)
    {
        lock (gate)
        {
            SweepExpired();
            if (!reservations.TryGetValue(reservationId, out var reservation) ||
                reservation.Status != InventoryReservationStatus.Active)
                throw new AppException(AppError.Conflict, "Active inventory hold is required.");
            reservation.Commit();
            return Task.CompletedTask;
        }
    }

    public Task<RoomAssignment> AssignAsync(Booking booking, Guid roomId, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (booking.Status != BookingStatus.Confirmed || !rooms.TryGetValue(roomId, out var room) ||
                room.PropertyId != booking.PropertyId || room.RoomTypeId != booking.RoomTypeId ||
                room.Status != RoomStatus.Available)
                throw new AppException(AppError.Conflict, "A confirmed booking and matching available room are required.");
            if (maintenance.Values.Any(block => block.RoomId == roomId &&
                block.StartDate < booking.CheckOutDate && booking.CheckInDate < block.EndDateExclusive))
                throw new AppException(AppError.Conflict, "Room is blocked for maintenance during the stay.");
            if (roomAssignments.Values.Any(a => a.RoomId == roomId && a.Status == RoomAssignmentStatus.Active &&
                a.Overlaps(booking.CheckInDate, booking.CheckOutDate)))
                throw new AppException(AppError.Conflict, "Physical room is already assigned for overlapping dates.");
            if (roomAssignments.Values.Count(a => a.BookingId == booking.Id &&
                a.Status == RoomAssignmentStatus.Active) >= booking.RoomQuantity)
                throw new AppException(AppError.Conflict, "All rooms for this booking are already assigned.");
            var assignment = new RoomAssignment(Guid.NewGuid(), booking.Id, roomId, booking.PropertyId,
                booking.RoomTypeId, booking.CheckInDate, booking.CheckOutDate);
            roomAssignments.Add(assignment.Id, assignment);
            return Task.FromResult(assignment);
        }
    }

    public Task<IReadOnlyList<RoomAssignment>> GetForBookingAsync(Guid bookingId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<RoomAssignment>>(
            roomAssignments.Values.Where(a => a.BookingId == bookingId && a.Status == RoomAssignmentStatus.Active).ToArray());
    }

    public Task ReleaseForBookingAsync(Guid bookingId, CancellationToken ct = default)
    {
        lock (gate)
        {
            foreach (var assignment in roomAssignments.Values.Where(a => a.BookingId == bookingId &&
                a.Status == RoomAssignmentStatus.Active)) assignment.Release();
            return Task.CompletedTask;
        }
    }

    private Room[] ActiveRooms(Guid roomTypeId, Guid? changedRoomId = null, RoomStatus? changedStatus = null) =>
        rooms.Values.Where(room => room.RoomTypeId == roomTypeId &&
            (room.Id == changedRoomId ? changedStatus : room.Status) == RoomStatus.Available).ToArray();

    private int EffectiveMaintenanceBlocked(int capacity, Room[] active, DateOnly date,
        RoomMaintenanceBlock? candidate = null)
    {
        var blockedIds = maintenance.Values.Where(block => block.Covers(date)).Select(block => block.RoomId).ToHashSet();
        if (candidate?.Covers(date) == true) blockedIds.Add(candidate.RoomId);
        var usablePhysical = active.Count(room => !blockedIds.Contains(room.Id));
        return Math.Max(0, capacity - usablePhysical);
    }

    private static void CheckReconfiguration(InventoryDay day, int capacity, int maintenanceBlocked)
    {
        if (capacity - day.ManualBlocked - maintenanceBlocked < day.ReservedQuantity)
            throw new AppException(AppError.Conflict, "Change would exceed sellable capacity already reserved.");
    }

    private void SweepExpired()
    {
        foreach (var reservation in reservations.Values.Where(r =>
            r.Status == InventoryReservationStatus.Active && r.ExpiresAtUtc <= DateTimeOffset.UtcNow))
        {
            ReleaseDays(reservation);
            reservation.Expire();
        }
    }

    private void ReleaseDays(InventoryReservation reservation)
    {
        foreach (var date in reservation.Nights()) inventory[(reservation.RoomTypeId, date)].Release(reservation.RoomQuantity);
    }

    private static IEnumerable<DateOnly> Days(DateOnly start, DateOnly endExclusive)
    {
        for (var date = start; date < endExclusive; date = date.AddDays(1)) yield return date;
    }

    private static void Add<T>(Dictionary<Guid, T> set, Guid id, T value)
    {
        if (!set.TryAdd(id, value)) throw new AppException(AppError.Conflict, "Record already exists.");
    }
}
