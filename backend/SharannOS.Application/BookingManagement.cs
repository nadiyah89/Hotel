using System.Text.Json;
using SharannOS.Domain;

namespace SharannOS.Application;

public sealed class BookingManagement(
    ITenancyStore tenancy, ICustomerRepository customers, IPropertyCatalogRepository catalog,
    IInventoryReservationRepository inventory, IPhysicalRoomAssignmentRepository assignments,
    IBookingRepository bookings, IStayRepository stays, IBookingQuoteProvider quotes,
    IBookingHoldPolicy holdPolicy, StaffScopeAuthorizer access)
{
    public async Task<Booking> CreateForCustomerAsync(string verifiedFirebaseUid, CreateBookingInput input,
        CancellationToken ct = default)
    {
        var customer = await RequireCustomerAsync(verifiedFirebaseUid, ct);
        return await CreateAsync(customer, input, BookingActorKind.Customer, customer.Id,
            $"customer:{customer.Id}", requirePublished: true, ct);
    }

    public async Task<Booking> CreateForStaffAsync(Guid staffId, Guid customerId, CreateBookingInput input,
        CancellationToken ct = default)
    {
        if (!await access.CanPropertyAsync(staffId, input.PropertyId, PermissionCodes.BookingCreateStaff, ct))
            throw new AppException(AppError.Forbidden, "Staff booking access is denied.");
        var customer = await customers.GetByIdAsync(customerId, ct);
        if (customer?.Status != CustomerStatus.Active)
            throw new AppException(AppError.NotFound, "Active customer not found.");
        return await CreateAsync(customer, input, BookingActorKind.Staff, staffId,
            $"staff:{staffId}", requirePublished: true, ct);
    }

    private async Task<Booking> CreateAsync(Customer customer, CreateBookingInput input,
        BookingActorKind actorKind, Guid actorId, string idempotencyScope, bool requirePublished, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.IdempotencyKey) || input.IdempotencyKey.Length > 128 ||
            input.RoomQuantity <= 0 || input.Guests is null || input.Guests.Count == 0 ||
            input.Guests.Count(x => x.IsPrimary) != 1 || !Enum.IsDefined(input.PaymentMode))
            throw new AppException(AppError.Invalid, "Valid idempotency key, rooms, guests and payment mode are required.");
        var fingerprint = JsonSerializer.Serialize(new { customer.Id, input.PropertyId, input.RoomTypeId,
            input.RatePlanId, input.CheckIn, input.CheckOut, input.RoomQuantity, input.PaymentMode, input.Guests });

        return await bookings.CreateIdempotentAsync(idempotencyScope, input.IdempotencyKey, fingerprint, async () =>
        {
            StayDates.Validate(input.CheckIn, input.CheckOut);
            var property = await tenancy.GetPropertyAsync(input.PropertyId, ct);
            if (property?.IsActive != true || (requirePublished && property.PublicationStatus != PropertyPublicationStatus.Published) ||
                (await tenancy.GetOrganizationAsync(property.OrganizationId, ct))?.IsActive != true)
                throw new AppException(AppError.NotFound, "Bookable property not found.");
            var roomType = await catalog.GetRoomTypeAsync(input.RoomTypeId, ct);
            var ratePlan = await catalog.GetRatePlanAsync(input.RatePlanId, ct);
            if (roomType?.IsActive != true || roomType.PropertyId != property.Id ||
                ratePlan?.IsActive != true || ratePlan.PropertyId != property.Id || ratePlan.RoomTypeId != roomType.Id)
                throw new AppException(AppError.Invalid, "Room type and rate plan must belong to the property.");
            if (input.Guests.Count > roomType.MaxOccupancy * input.RoomQuantity)
                throw new AppException(AppError.Invalid, "Guest count exceeds the selected room capacity.");
            var price = await quotes.QuoteAsync(ratePlan, input.CheckIn, input.CheckOut, input.RoomQuantity, ct);
            if (price.CurrencyCode != ratePlan.CurrencyCode || price.RoomQuantity != input.RoomQuantity)
                throw new AppException(AppError.Invalid, "Server quote does not match rate plan and room quantity.");
            var applicable = (await catalog.GetPoliciesAsync(property.Id, ct))
                .Where(policy => policy.EffectiveFrom <= input.CheckIn)
                .GroupBy(policy => policy.Kind)
                .Select(group => group.OrderByDescending(policy => policy.EffectiveFrom).First())
                .Select(policy => new BookingPolicyText(policy.Id, policy.Kind, policy.Text, policy.EffectiveFrom));
            if (!applicable.Any(policy => policy.Kind == PropertyPolicyKind.Cancellation))
                throw new AppException(AppError.Conflict, "An applicable cancellation policy is required.");
            var policies = new BookingPolicySnapshot(applicable);
            var expiry = holdPolicy.ExpiresAtUtc();
            var reservation = await inventory.ReserveAsync(roomType.Id, input.CheckIn, input.CheckOut,
                input.RoomQuantity, expiry, ct);
            try
            {
                return new Booking(Guid.NewGuid(), customer.Id, property.OrganizationId, property.Id,
                    roomType.Id, ratePlan.Id, reservation.Id, input.CheckIn, input.CheckOut,
                    input.PaymentMode, price, policies, input.Guests.Select(x => (x.Name, x.IsPrimary)),
                    actorKind, actorId);
            }
            catch
            {
                await inventory.ReleaseAsync(reservation.Id, ct);
                throw;
            }
        }, ct);
    }

    public async Task<Booking> GetForCustomerAsync(string verifiedFirebaseUid, Guid bookingId, CancellationToken ct = default)
    {
        var customer = await RequireCustomerAsync(verifiedFirebaseUid, ct);
        var booking = await bookings.GetAsync(bookingId, ct);
        if (booking is null || booking.CustomerId != customer.Id)
            throw new AppException(AppError.NotFound, "Booking not found.");
        return await bookings.ExecuteLockedAsync(booking.Id, () => RefreshAsync(booking, ct), ct);
    }

    public async Task<IReadOnlyList<Booking>> ListForCustomerAsync(string verifiedFirebaseUid, CancellationToken ct = default)
    {
        var customer = await RequireCustomerAsync(verifiedFirebaseUid, ct);
        var found = await bookings.GetForCustomerAsync(customer.Id, ct);
        foreach (var booking in found)
            await bookings.ExecuteLockedAsync(booking.Id, () => RefreshAsync(booking, ct), ct);
        return found;
    }

    public async Task<Booking> GetForStaffAsync(Guid staffId, Guid bookingId, string permission, CancellationToken ct = default)
    {
        var booking = await RequireStaffBookingAsync(staffId, bookingId, permission, ct);
        return await bookings.ExecuteLockedAsync(booking.Id, () => RefreshAsync(booking, ct), ct);
    }

    public async Task<IReadOnlyList<Booking>> ListForPropertyAsync(Guid staffId, Guid propertyId, CancellationToken ct = default)
    {
        if (!await access.CanPropertyAsync(staffId, propertyId, PermissionCodes.BookingRead, ct))
            throw new AppException(AppError.Forbidden, "Booking access is denied.");
        var found = await bookings.GetForPropertyAsync(propertyId, ct);
        foreach (var booking in found)
            await bookings.ExecuteLockedAsync(booking.Id, () => RefreshAsync(booking, ct), ct);
        return found;
    }

    public async Task<Booking> StartOnlineForCustomerAsync(string uid, Guid id, CancellationToken ct = default) =>
        await ChangeForCustomerAsync(uid, id, async (booking, customer) =>
        {
            RequireActiveHold(booking, BookingPaymentMode.Online);
            booking.StartOnlinePayment(BookingActorKind.Customer, customer.Id);
            await bookings.SaveAsync(booking, ct);
            return booking;
        }, ct);

    public async Task<Booking> StartOnlineForStaffAsync(Guid staffId, Guid id, CancellationToken ct = default) =>
        await ChangeForStaffAsync(staffId, id, PermissionCodes.BookingModify, async booking =>
        {
            RequireActiveHold(booking, BookingPaymentMode.Online);
            booking.StartOnlinePayment(BookingActorKind.Staff, staffId);
            await bookings.SaveAsync(booking, ct);
            return booking;
        }, ct);

    public async Task<Booking> ConfirmPayAtHotelForCustomerAsync(string uid, Guid id, CancellationToken ct = default) =>
        await ChangeForCustomerAsync(uid, id, async (booking, customer) =>
        {
            RequireActiveHold(booking, BookingPaymentMode.PayAtHotel);
            await inventory.CommitAsync(booking.InventoryReservationId, ct);
            booking.ConfirmPayAtHotel(BookingActorKind.Customer, customer.Id);
            await bookings.SaveAsync(booking, ct);
            return booking;
        }, ct);

    public async Task<Booking> ConfirmPayAtHotelForStaffAsync(Guid staffId, Guid id, CancellationToken ct = default) =>
        await ChangeForStaffAsync(staffId, id, PermissionCodes.BookingModify, async booking =>
        {
            RequireActiveHold(booking, BookingPaymentMode.PayAtHotel);
            await inventory.CommitAsync(booking.InventoryReservationId, ct);
            booking.ConfirmPayAtHotel(BookingActorKind.Staff, staffId);
            await bookings.SaveAsync(booking, ct);
            return booking;
        }, ct);

    public async Task<Booking> CancelForCustomerAsync(string uid, Guid id, CancellationToken ct = default) =>
        await ChangeForCustomerAsync(uid, id, (booking, customer) =>
            CancelAsync(booking, BookingActorKind.Customer, customer.Id, ct), ct);

    public async Task<Booking> CancelForStaffAsync(Guid staffId, Guid id, CancellationToken ct = default) =>
        await ChangeForStaffAsync(staffId, id, PermissionCodes.BookingCancelStaff,
            booking => CancelAsync(booking, BookingActorKind.Staff, staffId, ct), ct);

    private async Task<Booking> CancelAsync(Booking booking, BookingActorKind actor, Guid actorId, CancellationToken ct)
    {
        if (booking.Status is not (BookingStatus.PendingOnlinePayment or BookingStatus.Confirmed))
            throw new AppException(AppError.Conflict, "Booking cannot be cancelled from its current state.");
        await inventory.ReleaseAsync(booking.InventoryReservationId, ct);
        await assignments.ReleaseForBookingAsync(booking.Id, ct);
        booking.Cancel(actor, actorId);
        await bookings.SaveAsync(booking, ct);
        return booking;
    }

    public async Task<RoomAssignment> AssignRoomAsync(Guid staffId, Guid bookingId, Guid roomId, CancellationToken ct = default)
    {
        var booking = await RequireStaffBookingAsync(staffId, bookingId, PermissionCodes.StayAssignRoom, ct);
        return await bookings.ExecuteLockedAsync(booking.Id, async () =>
        {
            await RefreshAsync(booking, ct);
            return await assignments.AssignAsync(booking, roomId, ct);
        }, ct);
    }

    public async Task<IReadOnlyList<RoomAssignment>> GetAssignmentsAsync(Guid staffId, Guid bookingId, CancellationToken ct = default)
    {
        var booking = await RequireStaffBookingAsync(staffId, bookingId, PermissionCodes.BookingRead, ct);
        return await assignments.GetForBookingAsync(booking.Id, ct);
    }

    public async Task<Booking> CheckInAsync(Guid staffId, Guid bookingId, CancellationToken ct = default) =>
        await ChangeForStaffAsync(staffId, bookingId, PermissionCodes.StayCheckIn, async booking =>
        {
            if (booking.Status != BookingStatus.Confirmed ||
                (await assignments.GetForBookingAsync(booking.Id, ct)).Count != booking.RoomQuantity)
                throw new AppException(AppError.Conflict, "Confirmed booking with every room assigned is required.");
            var stay = new StayRecord(booking.Id, DateTimeOffset.UtcNow, staffId);
            await stays.AddAsync(stay, ct);
            booking.CheckIn(staffId);
            await bookings.SaveAsync(booking, ct);
            return booking;
        }, ct);

    public async Task<Booking> CheckOutAsync(Guid staffId, Guid bookingId, CancellationToken ct = default) =>
        await ChangeForStaffAsync(staffId, bookingId, PermissionCodes.StayCheckOut, async booking =>
        {
            if (booking.Status != BookingStatus.CheckedIn) throw new AppException(AppError.Conflict, "Checked-in booking is required.");
            var stay = await stays.GetAsync(booking.Id, ct) ?? throw new AppException(AppError.NotFound, "Stay not found.");
            stay.CheckOut(staffId, DateTimeOffset.UtcNow);
            booking.CheckOut(staffId);
            await stays.SaveAsync(stay, ct);
            await bookings.SaveAsync(booking, ct);
            return booking;
        }, ct);

    public async Task<Booking> CompleteAsync(Guid staffId, Guid bookingId, CancellationToken ct = default) =>
        await ChangeForStaffAsync(staffId, bookingId, PermissionCodes.StayCheckOut, async booking =>
        {
            if (booking.Status != BookingStatus.CheckedOut) throw new AppException(AppError.Conflict, "Checked-out booking is required.");
            var stay = await stays.GetAsync(booking.Id, ct) ?? throw new AppException(AppError.NotFound, "Stay not found.");
            stay.Complete(staffId, DateTimeOffset.UtcNow);
            booking.Complete(staffId);
            await stays.SaveAsync(stay, ct);
            await bookings.SaveAsync(booking, ct);
            return booking;
        }, ct);

    public async Task<StayRecord> GetStayAsync(Guid staffId, Guid bookingId, CancellationToken ct = default)
    {
        await RequireStaffBookingAsync(staffId, bookingId, PermissionCodes.BookingRead, ct);
        return await stays.GetAsync(bookingId, ct) ?? throw new AppException(AppError.NotFound, "Stay not found.");
    }

    private async Task<Booking> ChangeForStaffAsync(Guid staffId, Guid id, string permission,
        Func<Booking, Task<Booking>> action, CancellationToken ct)
    {
        var booking = await RequireStaffBookingAsync(staffId, id, permission, ct);
        return await bookings.ExecuteLockedAsync(booking.Id, async () =>
        {
            await RefreshAsync(booking, ct);
            return await action(booking);
        }, ct);
    }

    private async Task<Booking> ChangeForCustomerAsync(string uid, Guid id,
        Func<Booking, Customer, Task<Booking>> action, CancellationToken ct)
    {
        var customer = await RequireCustomerAsync(uid, ct);
        var booking = await bookings.GetAsync(id, ct);
        if (booking is null || booking.CustomerId != customer.Id)
            throw new AppException(AppError.NotFound, "Booking not found.");
        return await bookings.ExecuteLockedAsync(booking.Id, async () =>
        {
            await RefreshAsync(booking, ct);
            return await action(booking, customer);
        }, ct);
    }

    private async Task<Booking> RequireStaffBookingAsync(Guid staffId, Guid id, string permission, CancellationToken ct)
    {
        var booking = await bookings.GetAsync(id, ct) ?? throw new AppException(AppError.NotFound, "Booking not found.");
        if (!await access.CanPropertyAsync(staffId, booking.PropertyId, permission, ct))
            throw new AppException(AppError.Forbidden, "Booking property access is denied.");
        return booking;
    }

    private async Task<Customer> RequireCustomerAsync(string uid, CancellationToken ct)
    {
        var customer = await customers.GetByFirebaseUidAsync(uid, ct);
        if (customer?.Status != CustomerStatus.Active)
            throw new AppException(AppError.Forbidden, "Active customer identity is required.");
        return customer;
    }

    private async Task<Booking> RefreshAsync(Booking booking, CancellationToken ct)
    {
        if (booking.Status is BookingStatus.Held or BookingStatus.PendingOnlinePayment)
        {
            var reservation = await inventory.GetAsync(booking.InventoryReservationId, ct);
            if (reservation?.Status is InventoryReservationStatus.Expired or InventoryReservationStatus.Released)
            {
                booking.Expire();
                await bookings.SaveAsync(booking, ct);
            }
        }
        return booking;
    }

    private static void RequireActiveHold(Booking booking, BookingPaymentMode mode)
    {
        if (booking.Status != BookingStatus.Held || booking.PaymentMode != mode)
            throw new AppException(AppError.Conflict, "An active hold with the selected payment mode is required.");
    }
}
