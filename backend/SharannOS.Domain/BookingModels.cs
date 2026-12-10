using System.Collections.Immutable;

namespace SharannOS.Domain;

public enum BookingPaymentMode { Online, PayAtHotel }
public enum BookingStatus { Held, PendingOnlinePayment, Confirmed, CheckedIn, CheckedOut, Completed, Cancelled, Expired }
public enum BookingActorKind { Customer, Staff, System, PaymentProvider }

public sealed record BookingGuest
{
    public Guid Id { get; }
    public Guid BookingId { get; }
    public string Name { get; }
    public bool IsPrimary { get; }

    public BookingGuest(Guid id, Guid bookingId, string name, bool isPrimary)
    {
        if (id == Guid.Empty || bookingId == Guid.Empty || string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Guest ID, booking ID and name are required.");
        Id = id; BookingId = bookingId; Name = name.Trim(); IsPrimary = isPrimary;
    }
}

public sealed record BookingNight(Guid BookingId, Guid InventoryReservationId, Guid RoomTypeId,
    DateOnly Date, int RoomQuantity, decimal BaseRatePerRoom);

public sealed record BookingNightRate(DateOnly Date, decimal BaseAmountPerRoom);
public sealed record BookingMoneyLine(string Code, decimal Amount);

public sealed class BookingPriceSnapshot
{
    public string CurrencyCode { get; }
    public int RoomQuantity { get; }
    public ImmutableArray<BookingNightRate> NightlyRates { get; }
    public ImmutableArray<BookingMoneyLine> Taxes { get; }
    public ImmutableArray<BookingMoneyLine> Charges { get; }
    public decimal BaseTotal { get; }
    public decimal TaxTotal { get; }
    public decimal ChargeTotal { get; }
    public decimal GrandTotal { get; }

    public BookingPriceSnapshot(string currencyCode, int roomQuantity, IEnumerable<BookingNightRate> nightlyRates,
        IEnumerable<BookingMoneyLine> taxes, IEnumerable<BookingMoneyLine> charges)
    {
        if (currencyCode?.Length != 3 || !currencyCode.All(char.IsLetter) || roomQuantity <= 0)
            throw new ArgumentException("Valid currency and room quantity are required.");
        CurrencyCode = currencyCode.ToUpperInvariant(); RoomQuantity = roomQuantity;
        NightlyRates = nightlyRates.ToImmutableArray();
        Taxes = taxes.ToImmutableArray(); Charges = charges.ToImmutableArray();
        if (NightlyRates.IsEmpty || NightlyRates.Select(x => x.Date).Distinct().Count() != NightlyRates.Length ||
            NightlyRates.Any(x => x.Date == default || !ValidMoney(x.BaseAmountPerRoom)) ||
            Taxes.Concat(Charges).Any(x => string.IsNullOrWhiteSpace(x.Code) || !ValidMoney(x.Amount)))
            throw new ArgumentException("Snapshot requires unique valid nightly rates and non-negative money lines.");
        BaseTotal = NightlyRates.Sum(x => x.BaseAmountPerRoom) * roomQuantity;
        TaxTotal = Taxes.Sum(x => x.Amount); ChargeTotal = Charges.Sum(x => x.Amount);
        GrandTotal = BaseTotal + TaxTotal + ChargeTotal;
    }

    private static bool ValidMoney(decimal value) => value >= 0 && decimal.Round(value, 2) == value;
}

public sealed record BookingPolicyText(Guid SourcePolicyId, PropertyPolicyKind Kind, string Text, DateOnly EffectiveFrom);

public sealed class BookingPolicySnapshot
{
    public ImmutableArray<BookingPolicyText> Policies { get; }

    public BookingPolicySnapshot(IEnumerable<BookingPolicyText> policies)
    {
        Policies = policies.ToImmutableArray();
        if (!Policies.Any(x => x.Kind == PropertyPolicyKind.Cancellation) ||
            Policies.Any(x => x.SourcePolicyId == Guid.Empty || string.IsNullOrWhiteSpace(x.Text)))
            throw new ArgumentException("An applicable cancellation policy is required.");
    }
}

public sealed record BookingStatusHistory(Guid BookingId, BookingStatus? From, BookingStatus To,
    DateTimeOffset ChangedAtUtc, BookingActorKind ActorKind, Guid? ActorId, string Reason);

public sealed class Booking
{
    private ImmutableArray<BookingStatusHistory> history;
    public Guid Id { get; }
    public Guid CustomerId { get; }
    public Guid OrganizationId { get; }
    public Guid PropertyId { get; }
    public Guid RoomTypeId { get; }
    public Guid RatePlanId { get; }
    public Guid InventoryReservationId { get; }
    public DateOnly CheckInDate { get; }
    public DateOnly CheckOutDate { get; }
    public int RoomQuantity { get; }
    public BookingPaymentMode PaymentMode { get; }
    public BookingStatus Status { get; private set; } = BookingStatus.Held;
    public string? VerifiedPaymentEventId { get; private set; }
    public BookingPriceSnapshot PriceSnapshot { get; }
    public BookingPolicySnapshot PolicySnapshot { get; }
    public ImmutableArray<BookingGuest> Guests { get; }
    public ImmutableArray<BookingNight> Nights { get; }
    public ImmutableArray<BookingStatusHistory> History => history;

    public Booking(Guid id, Guid customerId, Guid organizationId, Guid propertyId, Guid roomTypeId,
        Guid ratePlanId, Guid inventoryReservationId, DateOnly checkIn, DateOnly checkOut,
        BookingPaymentMode paymentMode, BookingPriceSnapshot price, BookingPolicySnapshot policies,
        IEnumerable<(string Name, bool IsPrimary)> guests, BookingActorKind createdBy, Guid? creatorId)
    {
        if (new[] { id, customerId, organizationId, propertyId, roomTypeId, ratePlanId, inventoryReservationId }
            .Any(x => x == Guid.Empty) || checkIn == default || checkOut <= checkIn || !Enum.IsDefined(paymentMode))
            throw new ArgumentException("Valid booking identity, stay and payment mode are required.");
        Id = id; CustomerId = customerId; OrganizationId = organizationId; PropertyId = propertyId;
        RoomTypeId = roomTypeId; RatePlanId = ratePlanId; InventoryReservationId = inventoryReservationId;
        CheckInDate = checkIn; CheckOutDate = checkOut; PaymentMode = paymentMode;
        PriceSnapshot = price; PolicySnapshot = policies; RoomQuantity = price.RoomQuantity;
        Guests = guests.Select(x => new BookingGuest(Guid.NewGuid(), id, x.Name, x.IsPrimary)).ToImmutableArray();
        if (Guests.IsEmpty || Guests.Count(x => x.IsPrimary) != 1) throw new ArgumentException("Exactly one primary guest is required.");
        var expectedDates = Enumerable.Range(0, checkOut.DayNumber - checkIn.DayNumber)
            .Select(offset => checkIn.AddDays(offset)).ToArray();
        if (!expectedDates.SequenceEqual(price.NightlyRates.Select(x => x.Date)))
            throw new ArgumentException("Nightly price snapshot must cover each stay night in order.");
        Nights = price.NightlyRates.Select(x => new BookingNight(id, inventoryReservationId, roomTypeId,
            x.Date, RoomQuantity, x.BaseAmountPerRoom)).ToImmutableArray();
        history = [new(id, null, BookingStatus.Held, DateTimeOffset.UtcNow, createdBy, creatorId, "Inventory held")];
    }

    public void StartOnlinePayment(BookingActorKind actor, Guid? actorId) =>
        Move(BookingStatus.Held, BookingStatus.PendingOnlinePayment, actor, actorId, "Awaiting verified online payment",
            PaymentMode == BookingPaymentMode.Online);

    public void ConfirmPayAtHotel(BookingActorKind actor, Guid? actorId) =>
        Move(BookingStatus.Held, BookingStatus.Confirmed, actor, actorId, "Pay at Hotel confirmation",
            PaymentMode == BookingPaymentMode.PayAtHotel);

    // Only a future trusted payment integration should invoke this; no Task 2C API exposes it.
    public void ConfirmVerifiedOnlinePayment(string providerEventId)
    {
        if (string.IsNullOrWhiteSpace(providerEventId)) throw new ArgumentException("Verified provider event ID is required.");
        Move(BookingStatus.PendingOnlinePayment, BookingStatus.Confirmed,
            BookingActorKind.PaymentProvider, null, "Verified online payment", PaymentMode == BookingPaymentMode.Online);
        VerifiedPaymentEventId = providerEventId;
    }

    public void Expire() => Move(Status, BookingStatus.Expired, BookingActorKind.System, null, "Inventory hold expired",
        Status is BookingStatus.Held or BookingStatus.PendingOnlinePayment);
    public void Cancel(BookingActorKind actor, Guid? actorId) =>
        Move(Status, BookingStatus.Cancelled, actor, actorId, "Booking cancelled",
            Status is BookingStatus.PendingOnlinePayment or BookingStatus.Confirmed);
    public void CheckIn(Guid staffId) => Move(BookingStatus.Confirmed, BookingStatus.CheckedIn,
        BookingActorKind.Staff, staffId, "Checked in", true);
    public void CheckOut(Guid staffId) => Move(BookingStatus.CheckedIn, BookingStatus.CheckedOut,
        BookingActorKind.Staff, staffId, "Checked out", true);
    public void Complete(Guid staffId) => Move(BookingStatus.CheckedOut, BookingStatus.Completed,
        BookingActorKind.Staff, staffId, "Stay completed", true);

    private void Move(BookingStatus expected, BookingStatus next, BookingActorKind actor, Guid? actorId,
        string reason, bool guard)
    {
        if (!guard || Status != expected) throw new InvalidOperationException($"Invalid booking transition {Status} → {next}.");
        var prior = Status; Status = next;
        history = history.Add(new(Id, prior, next, DateTimeOffset.UtcNow, actor, actorId, reason));
    }
}

public enum RoomAssignmentStatus { Active, Released }

public sealed class RoomAssignment(Guid id, Guid bookingId, Guid roomId, Guid propertyId,
    Guid roomTypeId, DateOnly checkIn, DateOnly checkOut)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Assignment ID is required.");
    public Guid BookingId { get; } = bookingId != Guid.Empty ? bookingId : throw new ArgumentException("Booking ID is required.");
    public Guid RoomId { get; } = roomId != Guid.Empty ? roomId : throw new ArgumentException("Room ID is required.");
    public Guid PropertyId { get; } = propertyId != Guid.Empty ? propertyId : throw new ArgumentException("Property ID is required.");
    public Guid RoomTypeId { get; } = roomTypeId != Guid.Empty ? roomTypeId : throw new ArgumentException("Room type ID is required.");
    public DateOnly CheckIn { get; } = checkIn;
    public DateOnly CheckOut { get; } = checkOut > checkIn ? checkOut : throw new ArgumentException("Valid stay dates are required.");
    public RoomAssignmentStatus Status { get; private set; } = RoomAssignmentStatus.Active;
    public void Release() => Status = RoomAssignmentStatus.Released;
    public bool Overlaps(DateOnly start, DateOnly end) => CheckIn < end && start < CheckOut;
}

public sealed class StayRecord(Guid bookingId, DateTimeOffset checkedInAtUtc, Guid checkedInByStaffId)
{
    public Guid BookingId { get; } = bookingId;
    public DateTimeOffset CheckedInAtUtc { get; } = checkedInAtUtc;
    public Guid CheckedInByStaffId { get; } = checkedInByStaffId;
    public DateTimeOffset? CheckedOutAtUtc { get; private set; }
    public Guid? CheckedOutByStaffId { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public Guid? CompletedByStaffId { get; private set; }

    public void CheckOut(Guid staffId, DateTimeOffset at)
    {
        if (CheckedOutAtUtc is not null || at < CheckedInAtUtc) throw new InvalidOperationException("Stay cannot be checked out.");
        CheckedOutAtUtc = at; CheckedOutByStaffId = staffId;
    }

    public void Complete(Guid staffId, DateTimeOffset at)
    {
        if (CheckedOutAtUtc is null || CompletedAtUtc is not null || at < CheckedOutAtUtc)
            throw new InvalidOperationException("Stay cannot be completed.");
        CompletedAtUtc = at; CompletedByStaffId = staffId;
    }
}
