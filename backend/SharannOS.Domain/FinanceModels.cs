using System.Collections.Immutable;

namespace SharannOS.Domain;

public readonly record struct Money
{
    public decimal Amount { get; }
    public string Currency { get; }
    public Money(decimal amount, string currency)
    {
        if (amount < 0 || decimal.Round(amount, 2) != amount || currency?.Length != 3 ||
            !currency.All(char.IsLetter)) throw new ArgumentException("Valid non-negative money and currency are required.");
        Amount = amount;
        Currency = currency.ToUpperInvariant();
    }
    public void RequirePositive() { if (Amount <= 0) throw new ArgumentException("Amount must be positive."); }
}

public enum CustomerPaymentStatus { Pending, Captured, Failed, PartiallyRefunded, Refunded }
public enum PaymentAttemptStatus { Initiated, AwaitingProvider, Failed, Captured }
public enum ProviderEventStatus { Received, Verified, Rejected, Applied }
public enum RefundStatus { Requested, Approved, Rejected, Submitted, PartiallySettled, Settled, Failed }
public enum FinancialStream { CustomerRoomPayment, HotelSubscription, HotelBookingFee, CustomerRefund }
public enum InvoiceStatus { Draft, Issued, Cancelled, Settled }
public enum SettlementStatus { Pending, Settled, Failed }
public enum ReconciliationStatus { Open, Matched, Exception, Closed }

public sealed record FinancialStatusChange(string From, string To, DateTimeOffset AtUtc,
    Guid? ActorId, string Reason);

public sealed class CustomerPayment
{
    private ImmutableArray<FinancialStatusChange> history = [];
    public Guid Id { get; }
    public Guid BookingId { get; }
    public Guid CustomerId { get; }
    public Guid OrganizationId { get; }
    public Guid PropertyId { get; }
    public Money Amount { get; }
    public Money RefundedAmount { get; private set; }
    public CustomerPaymentStatus Status { get; private set; } = CustomerPaymentStatus.Pending;
    public ImmutableArray<FinancialStatusChange> History => history;
    public CustomerPayment(Guid id, Booking booking)
    {
        if (id == Guid.Empty || booking.PaymentMode != BookingPaymentMode.Online ||
            booking.Status != BookingStatus.PendingOnlinePayment)
            throw new ArgumentException("Pending online booking is required.");
        Id = id; BookingId = booking.Id; CustomerId = booking.CustomerId;
        OrganizationId = booking.OrganizationId; PropertyId = booking.PropertyId;
        Amount = new Money(booking.PriceSnapshot.GrandTotal, booking.PriceSnapshot.CurrencyCode);
        Amount.RequirePositive();
        RefundedAmount = new Money(0, Amount.Currency);
        history = [new("", CustomerPaymentStatus.Pending.ToString(), DateTimeOffset.UtcNow, null,
            "Online payment record created; no provider capture")];
    }
    // Called only by a future verified provider adapter; no Task 2D API can invoke this.
    public void ApplyVerifiedCapture(ProviderPaymentEvent providerEvent)
    {
        if (Status != CustomerPaymentStatus.Pending || providerEvent.Status != ProviderEventStatus.Verified ||
            providerEvent.PaymentId != Id || providerEvent.Amount != Amount)
            throw new InvalidOperationException("A matching verified provider capture is required.");
        Move(CustomerPaymentStatus.Captured, null, "Verified provider capture");
        providerEvent.MarkApplied();
    }
    public void RecordRefund(Money amount)
    {
        amount.RequirePositive();
        if (amount.Currency != Amount.Currency || Status is not (CustomerPaymentStatus.Captured or CustomerPaymentStatus.PartiallyRefunded) ||
            amount.Amount > Amount.Amount - RefundedAmount.Amount)
            throw new InvalidOperationException("Refund exceeds captured unrefunded value.");
        RefundedAmount = new Money(RefundedAmount.Amount + amount.Amount, Amount.Currency);
        Move(RefundedAmount.Amount == Amount.Amount ? CustomerPaymentStatus.Refunded : CustomerPaymentStatus.PartiallyRefunded,
            null, "Verified refund settlement");
    }
    private void Move(CustomerPaymentStatus next, Guid? actor, string reason)
    {
        history = history.Add(new(Status.ToString(), next.ToString(), DateTimeOffset.UtcNow, actor, reason));
        Status = next;
    }
}

public sealed class PaymentAttempt(Guid id, Guid paymentId, string idempotencyKey, Money amount)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Attempt ID required.");
    public Guid PaymentId { get; } = paymentId != Guid.Empty ? paymentId : throw new ArgumentException("Payment ID required.");
    public string IdempotencyKey { get; } = !string.IsNullOrWhiteSpace(idempotencyKey) ? idempotencyKey : throw new ArgumentException("Idempotency key required.");
    public Money Amount { get; } = amount;
    public PaymentAttemptStatus Status { get; private set; } = PaymentAttemptStatus.Initiated;
    public string? ProviderReference { get; private set; }
    public void MarkAwaitingProvider(string reference)
    {
        if (Status != PaymentAttemptStatus.Initiated || string.IsNullOrWhiteSpace(reference)) throw new InvalidOperationException();
        ProviderReference = reference; Status = PaymentAttemptStatus.AwaitingProvider;
    }
    public void MarkFailed() { if (Status != PaymentAttemptStatus.AwaitingProvider) throw new InvalidOperationException(); Status = PaymentAttemptStatus.Failed; }
}

public sealed class ProviderPaymentEvent(Guid id, Guid paymentId, string provider, string eventId,
    Money amount, DateTimeOffset receivedAtUtc)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Event ID required.");
    public Guid PaymentId { get; } = paymentId != Guid.Empty ? paymentId : throw new ArgumentException("Payment ID required.");
    public string Provider { get; } = !string.IsNullOrWhiteSpace(provider) ? provider : throw new ArgumentException("Provider required.");
    public string EventId { get; } = !string.IsNullOrWhiteSpace(eventId) ? eventId : throw new ArgumentException("Provider event ID required.");
    public Money Amount { get; } = amount;
    public DateTimeOffset ReceivedAtUtc { get; } = receivedAtUtc;
    public ProviderEventStatus Status { get; private set; } = ProviderEventStatus.Received;
    public void MarkVerified() { if (Status != ProviderEventStatus.Received) throw new InvalidOperationException(); Status = ProviderEventStatus.Verified; }
    public void MarkRejected() { if (Status != ProviderEventStatus.Received) throw new InvalidOperationException(); Status = ProviderEventStatus.Rejected; }
    public void MarkApplied() { if (Status != ProviderEventStatus.Verified) throw new InvalidOperationException(); Status = ProviderEventStatus.Applied; }
}

public sealed class RefundRequest
{
    private ImmutableArray<FinancialStatusChange> history = [];
    public Guid Id { get; }
    public Guid CustomerPaymentId { get; }
    public Guid BookingId { get; }
    public Guid CustomerId { get; }
    public Guid OrganizationId { get; }
    public Guid PropertyId { get; }
    public Money Amount { get; }
    public string Reason { get; }
    public RefundStatus Status { get; private set; } = RefundStatus.Requested;
    public ImmutableArray<FinancialStatusChange> History => history;
    public RefundRequest(Guid id, CustomerPayment payment, Money amount, string reason)
    {
        amount.RequirePositive();
        if (id == Guid.Empty || payment.Status is not (CustomerPaymentStatus.Captured or CustomerPaymentStatus.PartiallyRefunded) ||
            amount.Currency != payment.Amount.Currency || amount.Amount > payment.Amount.Amount - payment.RefundedAmount.Amount ||
            string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Captured refundable amount and reason required.");
        Id = id; CustomerPaymentId = payment.Id; BookingId = payment.BookingId;
        CustomerId = payment.CustomerId; OrganizationId = payment.OrganizationId; PropertyId = payment.PropertyId;
        Amount = amount; Reason = reason.Trim();
        history = [new("", RefundStatus.Requested.ToString(), DateTimeOffset.UtcNow, null, Reason)];
    }
    public void Approve(Guid superAdminId) => Move(RefundStatus.Requested, RefundStatus.Approved, superAdminId, "Approved");
    public void Reject(Guid superAdminId, string reason) => Move(RefundStatus.Requested, RefundStatus.Rejected, superAdminId, reason);
    // Submission and settlement remain unavailable until an approved provider/policy integration.
    private void Move(RefundStatus expected, RefundStatus next, Guid actor, string reason)
    {
        if (Status != expected || actor == Guid.Empty || string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Invalid refund transition.");
        history = history.Add(new(Status.ToString(), next.ToString(), DateTimeOffset.UtcNow, actor, reason));
        Status = next;
    }
}

public sealed record SubscriptionPlan(Guid Id, string Name, Money? Price, int? BillingDays, bool IsApproved)
{
    public static SubscriptionPlan Draft(Guid id, string name) =>
        id != Guid.Empty && !string.IsNullOrWhiteSpace(name)
            ? new(id, name.Trim(), null, null, false) : throw new ArgumentException("Plan ID and name required.");
}
public sealed record OrganizationSubscription(Guid Id, Guid OrganizationId, Guid PlanId,
    DateOnly StartsOn, DateOnly? EndsOn, bool IsActive);
public sealed record SubscriptionInvoice(Guid Id, Guid SubscriptionId, Guid OrganizationId,
    Money Amount, DateOnly IssuedOn, DateOnly DueOn, InvoiceStatus Status);
public sealed record SubscriptionPayment(Guid Id, Guid InvoiceId, Guid OrganizationId,
    Money Amount, SettlementStatus Status, string? ProviderReference);

public sealed record HotelBookingFee(Guid Id, Guid BookingId, Guid OrganizationId, Guid PropertyId,
    Money Amount, DateTimeOffset AccruedAtUtc, bool IsApprovedRate);
public sealed record BookingFeeInvoice(Guid Id, Guid OrganizationId, Money Amount,
    DateOnly IssuedOn, InvoiceStatus Status);
public sealed record BookingFeeSettlement(Guid Id, Guid InvoiceId, Guid OrganizationId,
    Money Amount, SettlementStatus Status, string? Reference);

public sealed record FinancialLedgerEntry(Guid Id, FinancialStream Stream, Guid OrganizationId,
    Guid? PropertyId, Guid SourceId, Money Amount, DateTimeOffset PostedAtUtc, string Direction);
public sealed record ReconciliationRecord(Guid Id, FinancialStream Stream, Guid OrganizationId,
    Guid? PropertyId, DateOnly PeriodStart, DateOnly PeriodEnd, ReconciliationStatus Status,
    Money? Expected, Money? Observed);
public sealed record ReconciliationException(Guid Id, Guid ReconciliationId, string Code,
    string Description, DateTimeOffset DetectedAtUtc, bool Resolved);
public sealed record FinancialAuditRecord(Guid Id, DateTimeOffset AtUtc, Guid ActorId,
    string Action, FinancialStream Stream, Guid? OrganizationId, Guid ResourceId, string Detail);
