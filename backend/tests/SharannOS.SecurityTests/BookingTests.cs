using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.SecurityTests;

public sealed class BookingTests
{
    [Fact]
    public async Task PayAtHotelRetainsEveryNightAndIdempotencyKeepsSnapshots()
    {
        var h = await Harness.CreateAsync();
        var input = h.Input(BookingPaymentMode.PayAtHotel, "same-key");
        var created = await h.Service.CreateForCustomerAsync(h.Customer.FirebaseUid, input);
        var retries = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => h.Service.CreateForCustomerAsync(h.Customer.FirebaseUid, input)));
        Assert.All(retries, x => Assert.Equal(created.Id, x.Id));
        Assert.Equal(1, h.Quote.Calls);
        Assert.Equal(2, created.Nights.Length);
        Assert.Equal(210m, created.PriceSnapshot.GrandTotal);

        h.Quote.BaseRate = 500m;
        await h.Catalog.AddPolicyAsync(new PropertyPolicy(Guid.NewGuid(), h.Property.Id,
            PropertyPolicyKind.Cancellation, "New policy", h.Start));
        await h.Service.ConfirmPayAtHotelForCustomerAsync(h.Customer.FirebaseUid, created.Id);
        Assert.Equal(BookingStatus.Confirmed, created.Status);
        Assert.Equal(InventoryReservationStatus.Committed,
            (await h.Catalog.GetAsync(created.InventoryReservationId))!.Status);
        Assert.Equal(0, (await h.Catalog.GetAvailabilityAsync(h.Type.Id, h.Start, h.End)).AvailableRooms);
        Assert.Equal(210m, created.PriceSnapshot.GrandTotal);
        Assert.Equal("Original policy", created.PolicySnapshot.Policies.Single().Text);
        Assert.Equal(2, created.History.Length);

        await h.Service.CancelForCustomerAsync(h.Customer.FirebaseUid, created.Id);
        Assert.Equal(1, (await h.Catalog.GetAvailabilityAsync(h.Type.Id, h.Start, h.End)).AvailableRooms);
        Assert.All((await h.Catalog.GetAvailabilityAsync(h.Type.Id, h.Start, h.End)).Nights,
            x => Assert.Equal(0, x.Reserved));
        Assert.Throws<InvalidOperationException>(() => created.CheckIn(Guid.NewGuid()));
    }

    [Fact]
    public async Task OnlinePendingExpiresAndCannotBeConfirmedLate()
    {
        var h = await Harness.CreateAsync();
        h.Hold.Expiry = DateTimeOffset.UtcNow.AddMilliseconds(150);
        var booking = await h.Service.CreateForCustomerAsync(h.Customer.FirebaseUid,
            h.Input(BookingPaymentMode.Online, "online"));
        await h.Service.StartOnlineForCustomerAsync(h.Customer.FirebaseUid, booking.Id);
        Assert.Equal(BookingStatus.PendingOnlinePayment, booking.Status);
        Assert.Null(booking.VerifiedPaymentEventId);
        await Task.Delay(220);
        await h.Service.GetForCustomerAsync(h.Customer.FirebaseUid, booking.Id);
        Assert.Equal(BookingStatus.Expired, booking.Status);
        Assert.Equal(1, (await h.Catalog.GetAvailabilityAsync(h.Type.Id, h.Start, h.End)).AvailableRooms);
        Assert.Throws<InvalidOperationException>(() => booking.ConfirmVerifiedOnlinePayment("late-event"));
        Assert.Throws<InvalidOperationException>(() => booking.ConfirmPayAtHotel(BookingActorKind.Customer, h.Customer.Id));
    }

    [Fact]
    public async Task OwnershipScopeAssignmentsAndStayTransitionsAreEnforced()
    {
        var h = await Harness.CreateAsync();
        var booking = await h.Service.CreateForCustomerAsync(h.Customer.FirebaseUid,
            h.Input(BookingPaymentMode.PayAtHotel, "stay"));
        var another = new Customer(Guid.NewGuid(), "other-firebase-uid", "+919111111111", "Other");
        await h.Catalog.AddAsync(another);
        var denied = await Assert.ThrowsAsync<AppException>(() => h.Service.GetForCustomerAsync(another.FirebaseUid, booking.Id));
        Assert.Equal(AppError.NotFound, denied.Error);
        await Assert.ThrowsAsync<AppException>(() => h.Service.GetForStaffAsync(h.UnassignedStaff.Id,
            booking.Id, PermissionCodes.BookingRead));

        await h.Service.ConfirmPayAtHotelForCustomerAsync(h.Customer.FirebaseUid, booking.Id);
        var wrongType = new RoomType(Guid.NewGuid(), h.Property.Id, "Suite", 2);
        await h.Catalog.AddRoomTypeAsync(wrongType);
        var wrongRoom = new Room(Guid.NewGuid(), h.Property.Id, wrongType.Id, "201");
        await h.Catalog.AddRoomAsync(wrongRoom);
        await Assert.ThrowsAsync<AppException>(() => h.Service.AssignRoomAsync(h.FrontDesk.Id, booking.Id, wrongRoom.Id));
        var replacement = new Room(Guid.NewGuid(), h.Property.Id, h.Type.Id, "102");
        await h.Catalog.AddRoomAsync(replacement);
        await h.Catalog.AddMaintenanceBlockAsync(new RoomMaintenanceBlock(Guid.NewGuid(), h.Room.Id,
            h.Start, h.End, "Repair"));
        await Assert.ThrowsAsync<AppException>(() => h.Service.AssignRoomAsync(h.FrontDesk.Id, booking.Id, h.Room.Id));
        await h.Service.AssignRoomAsync(h.FrontDesk.Id, booking.Id, replacement.Id);
        await Assert.ThrowsAsync<AppException>(() => h.Service.AssignRoomAsync(h.FrontDesk.Id, booking.Id, replacement.Id));
        await h.Service.CheckInAsync(h.FrontDesk.Id, booking.Id);
        await h.Service.CheckOutAsync(h.FrontDesk.Id, booking.Id);
        await h.Service.CompleteAsync(h.FrontDesk.Id, booking.Id);
        Assert.Equal(BookingStatus.Completed, booking.Status);
        Assert.Equal(5, booking.History.Length);
        await Assert.ThrowsAsync<AppException>(() => h.Service.CancelForCustomerAsync(h.Customer.FirebaseUid, booking.Id));
    }

    private sealed class Harness
    {
        public required InMemoryCatalogStore Catalog { get; init; }
        public required BookingManagement Service { get; init; }
        public required Customer Customer { get; init; }
        public required Property Property { get; init; }
        public required RoomType Type { get; init; }
        public required Room Room { get; init; }
        public required RatePlan Rate { get; init; }
        public required StaffUser FrontDesk { get; init; }
        public required StaffUser UnassignedStaff { get; init; }
        public required TestQuote Quote { get; init; }
        public required TestHold Hold { get; init; }
        public DateOnly Start { get; init; }
        public DateOnly End => Start.AddDays(2);

        public CreateBookingInput Input(BookingPaymentMode mode, string key) =>
            new(Property.Id, Type.Id, Rate.Id, Start, End, 1, mode,
                [new BookingGuestInput("Primary", true)], key);

        public static async Task<Harness> CreateAsync()
        {
            var tenancy = new InMemoryTenancyStore();
            var catalog = new InMemoryCatalogStore();
            var bookings = new InMemoryBookingStore();
            var organization = new Organization(Guid.NewGuid(), "Organization");
            var property = new Property(Guid.NewGuid(), organization.Id, "Hotel");
            property.SetPublicationStatus(PropertyPublicationStatus.Published);
            await tenancy.AddOrganizationAsync(organization);
            await tenancy.AddPropertyAsync(property);
            var customer = new Customer(Guid.NewGuid(), "firebase-uid", "+919000000000", "Customer");
            await catalog.AddAsync(customer);
            var type = new RoomType(Guid.NewGuid(), property.Id, "King", 2);
            var room = new Room(Guid.NewGuid(), property.Id, type.Id, "101");
            var rate = new RatePlan(Guid.NewGuid(), property.Id, type.Id, "Standard", "INR");
            await catalog.AddRoomTypeAsync(type);
            await catalog.AddRoomAsync(room);
            await catalog.AddRatePlanAsync(rate);
            var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
            for (var date = start; date < start.AddDays(2); date = date.AddDays(1))
                await catalog.ConfigureInventoryDayAsync(type.Id, date, 1, 0);
            await catalog.AddPolicyAsync(new PropertyPolicy(Guid.NewGuid(), property.Id,
                PropertyPolicyKind.Cancellation, "Original policy", start));
            var staff = new StaffUser(Guid.NewGuid(), "frontdesk@example.test", "Front Desk");
            var unassigned = new StaffUser(Guid.NewGuid(), "other@example.test", "Other");
            tenancy.AddProvisionedStaffUser(staff);
            tenancy.AddProvisionedStaffUser(unassigned);
            var membership = new StaffMembership(Guid.NewGuid(), staff.Id, organization.Id, OfficialRole.FrontDesk);
            await tenancy.AddMembershipAsync(membership);
            await tenancy.AddAssignmentAsync(new StaffPropertyAssignment(Guid.NewGuid(), membership.Id, property.Id));
            await tenancy.AddMembershipAsync(new StaffMembership(Guid.NewGuid(), unassigned.Id,
                organization.Id, OfficialRole.FrontDesk));
            var quote = new TestQuote();
            var hold = new TestHold();
            var access = new StaffScopeAuthorizer(tenancy, new SilentAudit());
            var service = new BookingManagement(tenancy, catalog, catalog, catalog, catalog,
                bookings, bookings, quote, hold, access);
            return new Harness { Catalog = catalog, Service = service, Customer = customer,
                Property = property, Type = type, Room = room, Rate = rate, FrontDesk = staff,
                UnassignedStaff = unassigned, Quote = quote, Hold = hold, Start = start };
        }
    }

    private sealed class TestQuote : IBookingQuoteProvider
    {
        public int Calls { get; private set; }
        public decimal BaseRate { get; set; } = 100m;
        public Task<BookingPriceSnapshot> QuoteAsync(RatePlan ratePlan, DateOnly start, DateOnly end,
            int quantity, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(new BookingPriceSnapshot(ratePlan.CurrencyCode, quantity,
                Enumerable.Range(0, end.DayNumber - start.DayNumber)
                    .Select(x => new BookingNightRate(start.AddDays(x), BaseRate)),
                [new BookingMoneyLine("test-tax", 10m)], []));
        }
    }

    private sealed class TestHold : IBookingHoldPolicy
    {
        public DateTimeOffset Expiry { get; set; } = DateTimeOffset.UtcNow.AddMinutes(5);
        public DateTimeOffset ExpiresAtUtc() => Expiry;
    }

    private sealed class SilentAudit : IAuditSink
    {
        public Task RecordAsync(AuditEvent auditEvent, CancellationToken ct = default) => Task.CompletedTask;
    }
}
