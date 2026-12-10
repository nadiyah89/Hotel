using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.SecurityTests;

public sealed class FinanceTests
{
    [Fact]
    public async Task SeparateStreamsValidateAmountsAndDeduplicateRecords()
    {
        Assert.Throws<ArgumentException>(() => new Money(-1, "INR"));
        Assert.Throws<ArgumentException>(() => new Money(1.234m, "INR"));
        Assert.Throws<ArgumentException>(() => new Money(1, "bad-code"));
        var store = new InMemoryFinanceStore();
        var online = Booking(BookingPaymentMode.Online);
        online.StartOnlinePayment(BookingActorKind.Customer, online.CustomerId);
        var first = await store.EnsureCustomerPaymentAsync(online);
        var again = await store.EnsureCustomerPaymentAsync(online);
        Assert.Equal(first.Id, again.Id);
        Assert.Equal(CustomerPaymentStatus.Pending, first.Status);
        Assert.Empty(await store.GetLedgerAsync(online.OrganizationId, null));
        Assert.Empty(await store.GetBookingFeesAsync(online.PropertyId));
        Assert.Empty(await store.GetSubscriptionsAsync(online.OrganizationId));
        var payAtHotel = Booking(BookingPaymentMode.PayAtHotel);
        payAtHotel.ConfirmPayAtHotel(BookingActorKind.Customer, payAtHotel.CustomerId);
        Assert.Throws<ArgumentException>(() => new CustomerPayment(Guid.NewGuid(), payAtHotel));

        var actor = Guid.NewGuid();
        var draft = await store.AddDraftPlanAsync("Draft", "plan-key", actor);
        Assert.Equal(draft.Id, (await store.AddDraftPlanAsync("Draft", "plan-key", actor)).Id);
        Assert.False(draft.IsApproved);
        Assert.Null(draft.Price);
        Assert.Contains(await store.GetPlatformAuditAsync(), x => x.Action == "subscription.planDrafted" &&
            x.OrganizationId is null);
        await Assert.ThrowsAsync<AppException>(() => store.AddDraftPlanAsync("Different", "plan-key", actor));
    }

    [Fact]
    public async Task RefundIdempotencyPartialLimitsAndTransitions()
    {
        var store = new InMemoryFinanceStore();
        var booking = Booking(BookingPaymentMode.Online);
        booking.StartOnlinePayment(BookingActorKind.Customer, booking.CustomerId);
        var payment = await store.EnsureCustomerPaymentAsync(booking);
        await Assert.ThrowsAsync<AppException>(() => store.AddRefundIdempotentAsync(payment,
            new Money(10, "INR"), "Test", "r1", Guid.NewGuid()));
        var eventRecord = new ProviderPaymentEvent(Guid.NewGuid(), payment.Id, "test-only", "event-1",
            payment.Amount, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => payment.ApplyVerifiedCapture(eventRecord));
        eventRecord.MarkVerified();
        payment.ApplyVerifiedCapture(eventRecord);
        Assert.Equal(CustomerPaymentStatus.Captured, payment.Status);

        var actor = Guid.NewGuid();
        var first = await store.AddRefundIdempotentAsync(payment, new Money(40, "INR"), "Partial", "r1", actor);
        Assert.Equal(first.Id, (await store.AddRefundIdempotentAsync(payment,
            new Money(40, "INR"), "Partial", "r1", actor)).Id);
        await Assert.ThrowsAsync<AppException>(() => store.AddRefundIdempotentAsync(payment,
            new Money(41, "INR"), "Changed", "r1", actor));
        await Assert.ThrowsAsync<AppException>(() => store.AddRefundIdempotentAsync(payment,
            new Money(70, "INR"), "Too much", "r2", actor));
        var second = await store.AddRefundIdempotentAsync(payment, new Money(60, "INR"), "Remainder", "r2", actor);
        await store.ApproveRefundAsync(first.Id, actor, true, "Approved");
        Assert.Equal(RefundStatus.Approved, first.Status);
        Assert.Equal(2, first.History.Length);
        await Assert.ThrowsAsync<AppException>(() => store.ApproveRefundAsync(first.Id, actor, true, "Again"));
        await store.ApproveRefundAsync(second.Id, actor, false, "Rejected");
        Assert.Equal(RefundStatus.Rejected, second.Status);
        Assert.Equal(0, payment.RefundedAmount.Amount);
        Assert.Equal(CustomerPaymentStatus.Captured, payment.Status);
    }

    [Fact]
    public async Task RefundApprovalAndPropertyFinanceRequireCorrectScope()
    {
        var tenancy = new InMemoryTenancyStore();
        var org = new Organization(Guid.NewGuid(), "Org");
        var property = new Property(Guid.NewGuid(), org.Id, "Hotel");
        var other = new Property(Guid.NewGuid(), org.Id, "Other");
        await tenancy.AddOrganizationAsync(org);
        await tenancy.AddPropertyAsync(property);
        await tenancy.AddPropertyAsync(other);
        var accounts = new StaffUser(Guid.NewGuid(), "accounts@example.test", "Accounts");
        var super = new StaffUser(Guid.NewGuid(), "super@example.test", "Super");
        tenancy.AddProvisionedStaffUser(accounts);
        tenancy.AddProvisionedStaffUser(super);
        var membership = new StaffMembership(Guid.NewGuid(), accounts.Id, org.Id, OfficialRole.Accounts);
        await tenancy.AddMembershipAsync(membership);
        await tenancy.AddAssignmentAsync(new StaffPropertyAssignment(Guid.NewGuid(), membership.Id, property.Id));
        tenancy.AddProvisionedPlatformMembership(new StaffMembership(Guid.NewGuid(), super.Id,
            null, OfficialRole.SharannOSSuperAdmin));
        var access = new StaffScopeAuthorizer(tenancy, new SilentAudit());
        Assert.True(await access.CanPropertyAsync(accounts.Id, property.Id, PermissionCodes.BookingFeeRead));
        Assert.False(await access.CanPropertyAsync(accounts.Id, other.Id, PermissionCodes.BookingFeeRead));
        Assert.False(await access.CanPlatformAsync(accounts.Id, PermissionCodes.RefundApprove));
        Assert.True(await access.CanPlatformAsync(super.Id, PermissionCodes.RefundApprove));
        var finance = new FinanceManagement(new InMemoryFinanceStore(), null!, access, tenancy);
        Assert.Empty(await finance.GetPropertyLedgerAsync(accounts.Id, property.Id, null));
        await Assert.ThrowsAsync<AppException>(() => finance.GetPropertyLedgerAsync(accounts.Id, other.Id, null));
        await Assert.ThrowsAsync<AppException>(() => finance.GetLedgerAsync(accounts.Id, org.Id, null));
        Assert.Empty(await finance.GetLedgerAsync(super.Id, org.Id, null));
        await Assert.ThrowsAsync<AppException>(() => finance.GetPlatformAuditAsync(accounts.Id));
        Assert.Empty(await finance.GetPlatformAuditAsync(super.Id));
    }

    private static Booking Booking(BookingPaymentMode mode)
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var price = new BookingPriceSnapshot("INR", 1, [new BookingNightRate(start, 100)], [], []);
        var policy = new BookingPolicySnapshot([new BookingPolicyText(Guid.NewGuid(),
            PropertyPolicyKind.Cancellation, "Test policy", start)]);
        return new Booking(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), start, start.AddDays(1), mode,
            price, policy, [("Guest", true)], BookingActorKind.Customer, Guid.NewGuid());
    }
    private sealed class SilentAudit : IAuditSink
    {
        public Task RecordAsync(AuditEvent auditEvent, CancellationToken ct = default) => Task.CompletedTask;
    }
}
