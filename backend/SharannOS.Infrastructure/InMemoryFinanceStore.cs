using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Infrastructure;

// Process-local placeholder. The future SQL adapter must use transactions and unique constraints.
public sealed class InMemoryFinanceStore : IFinanceRepository
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, CustomerPayment> payments = [];
    private readonly Dictionary<Guid, PaymentAttempt> attempts = [];
    private readonly Dictionary<Guid, ProviderPaymentEvent> events = [];
    private readonly Dictionary<Guid, RefundRequest> refunds = [];
    private readonly Dictionary<(Guid Actor, string Key), (Guid Id, string Fingerprint)> refundKeys = [];
    private readonly Dictionary<Guid, SubscriptionPlan> plans = [];
    private readonly Dictionary<(Guid Actor, string Key), (Guid Id, string Name)> planKeys = [];
    private readonly Dictionary<Guid, OrganizationSubscription> subscriptions = [];
    private readonly Dictionary<Guid, SubscriptionInvoice> subscriptionInvoices = [];
    private readonly Dictionary<Guid, SubscriptionPayment> subscriptionPayments = [];
    private readonly Dictionary<Guid, HotelBookingFee> bookingFees = [];
    private readonly Dictionary<Guid, BookingFeeInvoice> bookingFeeInvoices = [];
    private readonly Dictionary<Guid, BookingFeeSettlement> bookingFeeSettlements = [];
    private readonly Dictionary<Guid, FinancialLedgerEntry> ledger = [];
    private readonly Dictionary<Guid, ReconciliationRecord> reconciliations = [];
    private readonly Dictionary<Guid, ReconciliationException> exceptions = [];
    private readonly List<FinancialAuditRecord> audit = [];

    public Task<CustomerPayment> EnsureCustomerPaymentAsync(Booking booking, CancellationToken ct = default)
    {
        lock (gate)
        {
            var existing = payments.Values.FirstOrDefault(x => x.BookingId == booking.Id);
            if (existing is not null) return Task.FromResult(existing);
            var payment = new CustomerPayment(Guid.NewGuid(), booking);
            payments.Add(payment.Id, payment);
            return Task.FromResult(payment);
        }
    }
    public Task<CustomerPayment?> GetCustomerPaymentAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult(payments.GetValueOrDefault(id)); }
    public Task<CustomerPayment?> GetPaymentForBookingAsync(Guid bookingId, CancellationToken ct = default)
    { lock (gate) return Task.FromResult(payments.Values.FirstOrDefault(x => x.BookingId == bookingId)); }
    public Task<IReadOnlyList<PaymentAttempt>> GetAttemptsAsync(Guid paymentId, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<PaymentAttempt>>(attempts.Values.Where(x => x.PaymentId == paymentId).ToArray()); }
    public Task<IReadOnlyList<ProviderPaymentEvent>> GetProviderEventsAsync(Guid paymentId, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<ProviderPaymentEvent>>(events.Values.Where(x => x.PaymentId == paymentId).ToArray()); }
    public Task<RefundRequest> AddRefundIdempotentAsync(CustomerPayment payment, Money amount,
        string reason, string key, Guid actorId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || string.IsNullOrWhiteSpace(reason))
            throw new AppException(AppError.Invalid, "Refund reason and idempotency key required.");
        lock (gate)
        {
            var pair = (actorId, key);
            var fingerprint = $"{payment.Id}|{amount.Currency}|{amount.Amount}|{reason.Trim()}";
            if (refundKeys.TryGetValue(pair, out var prior))
            {
                if (prior.Fingerprint != fingerprint) throw new AppException(AppError.Conflict, "Idempotency key reused with different refund.");
                return Task.FromResult(refunds[prior.Id]);
            }
            if (payment.Status is not (CustomerPaymentStatus.Captured or CustomerPaymentStatus.PartiallyRefunded))
                throw new AppException(AppError.Conflict, "Only verified captured funds may be refunded.");
            var reserved = refunds.Values.Where(x => x.CustomerPaymentId == payment.Id &&
                x.Status is not (RefundStatus.Rejected or RefundStatus.Failed))
                .Sum(x => x.Amount.Amount);
            if (amount.Currency != payment.Amount.Currency || amount.Amount <= 0 ||
                amount.Amount > payment.Amount.Amount - payment.RefundedAmount.Amount - reserved)
                throw new AppException(AppError.Conflict, "Refund exceeds unallocated captured amount.");
            var refund = new RefundRequest(Guid.NewGuid(), payment, amount, reason);
            refunds.Add(refund.Id, refund);
            refundKeys.Add(pair, (refund.Id, fingerprint));
            audit.Add(new(Guid.NewGuid(), DateTimeOffset.UtcNow, actorId, "refund.requested",
                FinancialStream.CustomerRefund, payment.OrganizationId, refund.Id, reason));
            return Task.FromResult(refund);
        }
    }
    public Task<RefundRequest?> GetRefundAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult(refunds.GetValueOrDefault(id)); }
    public Task<IReadOnlyList<RefundRequest>> GetRefundsForPaymentAsync(Guid paymentId, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<RefundRequest>>(refunds.Values.Where(x => x.CustomerPaymentId == paymentId).ToArray()); }
    public Task<RefundRequest> ApproveRefundAsync(Guid id, Guid superAdminId, bool approve,
        string reason, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!refunds.TryGetValue(id, out var refund)) throw new AppException(AppError.NotFound, "Refund not found.");
            if (refund.Status != RefundStatus.Requested || (!approve && string.IsNullOrWhiteSpace(reason)))
                throw new AppException(AppError.Conflict, "Refund decision is invalid for its current state.");
            if (approve) refund.Approve(superAdminId); else refund.Reject(superAdminId, reason);
            audit.Add(new(Guid.NewGuid(), DateTimeOffset.UtcNow, superAdminId,
                approve ? "refund.approved" : "refund.rejected", FinancialStream.CustomerRefund,
                refund.OrganizationId, id, reason));
            return Task.FromResult(refund);
        }
    }
    public Task<SubscriptionPlan> AddDraftPlanAsync(string name, string key, Guid actorId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || string.IsNullOrWhiteSpace(name))
            throw new AppException(AppError.Invalid, "Plan name and idempotency key required.");
        lock (gate)
        {
            var pair = (actorId, key);
            if (planKeys.TryGetValue(pair, out var prior))
            {
                if (prior.Name != name.Trim()) throw new AppException(AppError.Conflict, "Idempotency key reused with different plan.");
                return Task.FromResult(plans[prior.Id]);
            }
            var plan = SubscriptionPlan.Draft(Guid.NewGuid(), name);
            plans.Add(plan.Id, plan); planKeys.Add(pair, (plan.Id, plan.Name));
            audit.Add(new(Guid.NewGuid(), DateTimeOffset.UtcNow, actorId, "subscription.planDrafted",
                FinancialStream.HotelSubscription, null, plan.Id, plan.Name));
            return Task.FromResult(plan);
        }
    }
    public Task<IReadOnlyList<SubscriptionPlan>> GetPlansAsync(CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<SubscriptionPlan>>(plans.Values.ToArray()); }
    public Task<IReadOnlyList<OrganizationSubscription>> GetSubscriptionsAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<OrganizationSubscription>>(subscriptions.Values.Where(x => x.OrganizationId == id).ToArray()); }
    public Task<IReadOnlyList<SubscriptionInvoice>> GetSubscriptionInvoicesAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<SubscriptionInvoice>>(subscriptionInvoices.Values.Where(x => x.OrganizationId == id).ToArray()); }
    public Task<IReadOnlyList<SubscriptionPayment>> GetSubscriptionPaymentsAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<SubscriptionPayment>>(subscriptionPayments.Values.Where(x => x.OrganizationId == id).ToArray()); }
    public Task<IReadOnlyList<HotelBookingFee>> GetBookingFeesAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<HotelBookingFee>>(bookingFees.Values.Where(x => x.PropertyId == id).ToArray()); }
    public Task<IReadOnlyList<BookingFeeInvoice>> GetBookingFeeInvoicesAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<BookingFeeInvoice>>(bookingFeeInvoices.Values.Where(x => x.OrganizationId == id).ToArray()); }
    public Task<IReadOnlyList<BookingFeeSettlement>> GetBookingFeeSettlementsAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<BookingFeeSettlement>>(bookingFeeSettlements.Values.Where(x => x.OrganizationId == id).ToArray()); }
    public Task<IReadOnlyList<FinancialLedgerEntry>> GetLedgerAsync(Guid id, FinancialStream? stream, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<FinancialLedgerEntry>>(ledger.Values.Where(x => x.OrganizationId == id && (stream is null || x.Stream == stream)).ToArray()); }
    public Task<IReadOnlyList<ReconciliationRecord>> GetReconciliationsAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<ReconciliationRecord>>(reconciliations.Values.Where(x => x.OrganizationId == id).ToArray()); }
    public Task<IReadOnlyList<ReconciliationException>> GetExceptionsAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<ReconciliationException>>(exceptions.Values.Where(x => x.ReconciliationId == id).ToArray()); }
    public Task<IReadOnlyList<FinancialAuditRecord>> GetAuditAsync(Guid id, CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<FinancialAuditRecord>>(audit.Where(x => x.OrganizationId == id).ToArray()); }
    public Task<IReadOnlyList<FinancialAuditRecord>> GetPlatformAuditAsync(CancellationToken ct = default)
    { lock (gate) return Task.FromResult<IReadOnlyList<FinancialAuditRecord>>(audit.ToArray()); }
}
