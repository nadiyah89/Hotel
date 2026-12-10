namespace SharannOS.Domain;

public sealed class RoomType(Guid id, Guid propertyId, string name, int maxOccupancy)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Room type ID is required.");
    public Guid PropertyId { get; } = propertyId != Guid.Empty ? propertyId : throw new ArgumentException("Property ID is required.");
    public string Name { get; } = !string.IsNullOrWhiteSpace(name) ? name.Trim() : throw new ArgumentException("Name is required.");
    public int MaxOccupancy { get; } = maxOccupancy > 0 ? maxOccupancy : throw new ArgumentOutOfRangeException(nameof(maxOccupancy));
    public bool IsActive { get; private set; } = true;
    public void Deactivate() => IsActive = false;
}

public enum RoomStatus { Available, OutOfService, Retired }

public sealed class Room(Guid id, Guid propertyId, Guid roomTypeId, string number)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Room ID is required.");
    public Guid PropertyId { get; } = propertyId != Guid.Empty ? propertyId : throw new ArgumentException("Property ID is required.");
    public Guid RoomTypeId { get; } = roomTypeId != Guid.Empty ? roomTypeId : throw new ArgumentException("Room type ID is required.");
    public string Number { get; } = !string.IsNullOrWhiteSpace(number) ? number.Trim() : throw new ArgumentException("Room number is required.");
    public RoomStatus Status { get; private set; } = RoomStatus.Available;
    public void SetStatus(RoomStatus status) => Status = Enum.IsDefined(status) ? status : throw new ArgumentException("Invalid room status.");
}

public sealed record RoomMaintenanceBlock
{
    public Guid Id { get; }
    public Guid RoomId { get; }
    public DateOnly StartDate { get; }
    public DateOnly EndDateExclusive { get; }
    public string Reason { get; }

    public RoomMaintenanceBlock(Guid id, Guid roomId, DateOnly startDate, DateOnly endDateExclusive, string reason)
    {
        if (id == Guid.Empty || roomId == Guid.Empty || startDate == default || endDateExclusive <= startDate ||
            string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Valid maintenance dates and reason are required.");
        Id = id; RoomId = roomId; StartDate = startDate; EndDateExclusive = endDateExclusive; Reason = reason.Trim();
    }

    public bool Covers(DateOnly date) => StartDate <= date && date < EndDateExclusive;
}

public sealed class RatePlan(Guid id, Guid propertyId, Guid roomTypeId, string name, string currencyCode)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Rate plan ID is required.");
    public Guid PropertyId { get; } = propertyId != Guid.Empty ? propertyId : throw new ArgumentException("Property ID is required.");
    public Guid RoomTypeId { get; } = roomTypeId != Guid.Empty ? roomTypeId : throw new ArgumentException("Room type ID is required.");
    public string Name { get; } = !string.IsNullOrWhiteSpace(name) ? name.Trim() : throw new ArgumentException("Name is required.");
    public string CurrencyCode { get; } = currencyCode?.Length == 3 && currencyCode.All(char.IsLetter)
        ? currencyCode.ToUpperInvariant() : throw new ArgumentException("ISO currency code is required.");
    public bool IsActive { get; private set; } = true;
    public void Deactivate() => IsActive = false;
}

public sealed record NightlyPrice
{
    public Guid RatePlanId { get; }
    public DateOnly Date { get; }
    public decimal BaseAmount { get; }

    public NightlyPrice(Guid ratePlanId, DateOnly date, decimal baseAmount)
    {
        if (ratePlanId == Guid.Empty || date == default || baseAmount < 0 || decimal.Round(baseAmount, 2) != baseAmount)
            throw new ArgumentException("Valid date and non-negative two-decimal price are required.");
        RatePlanId = ratePlanId; Date = date; BaseAmount = baseAmount;
    }
}

public sealed class InventoryDay
{
    public Guid RoomTypeId { get; }
    public DateOnly Date { get; }
    public int PhysicalCapacity { get; private set; }
    public int ManualBlocked { get; private set; }
    public int MaintenanceBlocked { get; private set; }
    public int ReservedQuantity { get; private set; }
    public int SellableCapacity => PhysicalCapacity - ManualBlocked - MaintenanceBlocked;
    public int AvailableQuantity => SellableCapacity - ReservedQuantity;

    public InventoryDay(Guid roomTypeId, DateOnly date, int physicalCapacity, int manualBlocked, int maintenanceBlocked)
    {
        if (roomTypeId == Guid.Empty || date == default) throw new ArgumentException("Inventory key is required.");
        RoomTypeId = roomTypeId; Date = date;
        Configure(physicalCapacity, manualBlocked, maintenanceBlocked);
    }

    public void Configure(int physicalCapacity, int manualBlocked, int maintenanceBlocked)
    {
        if (physicalCapacity < 0 || manualBlocked < 0 || maintenanceBlocked < 0 ||
            manualBlocked > physicalCapacity || maintenanceBlocked > physicalCapacity - manualBlocked ||
            physicalCapacity - manualBlocked - maintenanceBlocked < ReservedQuantity)
            throw new ArgumentException("Blocks and reservations cannot exceed physical capacity.");
        PhysicalCapacity = physicalCapacity; ManualBlocked = manualBlocked; MaintenanceBlocked = maintenanceBlocked;
    }

    public bool TryReserve(int quantity)
    {
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (quantity > AvailableQuantity) return false;
        ReservedQuantity += quantity;
        return true;
    }

    public void Release(int quantity)
    {
        if (quantity <= 0 || quantity > ReservedQuantity) throw new ArgumentOutOfRangeException(nameof(quantity));
        ReservedQuantity -= quantity;
    }
}

public enum InventoryReservationStatus { Active, Committed, Released, Expired }

public sealed class InventoryReservation
{
    public Guid Id { get; }
    public Guid RoomTypeId { get; }
    public DateOnly CheckIn { get; }
    public DateOnly CheckOut { get; }
    public int RoomQuantity { get; }
    public DateTimeOffset ExpiresAtUtc { get; }
    public InventoryReservationStatus Status { get; private set; } = InventoryReservationStatus.Active;

    public InventoryReservation(Guid id, Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, int roomQuantity, DateTimeOffset expiresAtUtc)
    {
        if (id == Guid.Empty || roomTypeId == Guid.Empty || checkIn == default || checkOut <= checkIn ||
            roomQuantity <= 0 || expiresAtUtc <= DateTimeOffset.UtcNow)
            throw new ArgumentException("Valid stay, room quantity and future expiry are required.");
        Id = id; RoomTypeId = roomTypeId; CheckIn = checkIn; CheckOut = checkOut;
        RoomQuantity = roomQuantity; ExpiresAtUtc = expiresAtUtc;
    }

    public IEnumerable<DateOnly> Nights()
    {
        for (var day = CheckIn; day < CheckOut; day = day.AddDays(1)) yield return day;
    }

    public void Release() => Status = InventoryReservationStatus.Released;
    public void Expire() => Status = InventoryReservationStatus.Expired;
    public void Commit()
    {
        if (Status != InventoryReservationStatus.Active) throw new InvalidOperationException("Only an active hold can be committed.");
        Status = InventoryReservationStatus.Committed;
    }
}
