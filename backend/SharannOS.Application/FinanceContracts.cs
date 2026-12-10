using SharannOS.Domain;

namespace SharannOS.Application;

public interface IFinanceRepository
{
    Task<CustomerPayment> EnsureCustomerPaymentAsync(Booking booking, CancellationToken ct = default);
    Task<CustomerPayment?> GetCustomerPaymentAsync(Guid id, CancellationToken ct = default);
    Task<CustomerPayment?> GetPaymentForBookingAsync(Guid bookingId, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentAttempt>> GetAttemptsAsync(Guid paymentId, CancellationToken ct = default);
    Task<IReadOnlyList<ProviderPaymentEvent>> GetProviderEventsAsync(Guid paymentId, CancellationToken ct = default);
    Task<RefundRequest> AddRefundIdempotentAsync(CustomerPayment payment, Money amount,
        string reason, string key, Guid actorId, CancellationToken ct = default);
    Task<RefundRequest?> GetRefundAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<RefundRequest>> GetRefundsForPaymentAsync(Guid paymentId, CancellationToken ct = default);
    Task<RefundRequest> ApproveRefundAsync(Guid id, Guid superAdminId, bool approve,
        string reason, CancellationToken ct = default);
    Task<SubscriptionPlan> AddDraftPlanAsync(string name, string key, Guid actorId, CancellationToken ct = default);
    Task<IReadOnlyList<SubscriptionPlan>> GetPlansAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OrganizationSubscription>> GetSubscriptionsAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<SubscriptionInvoice>> GetSubscriptionInvoicesAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<SubscriptionPayment>> GetSubscriptionPaymentsAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<HotelBookingFee>> GetBookingFeesAsync(Guid propertyId, CancellationToken ct = default);
    Task<IReadOnlyList<BookingFeeInvoice>> GetBookingFeeInvoicesAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<BookingFeeSettlement>> GetBookingFeeSettlementsAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialLedgerEntry>> GetLedgerAsync(Guid organizationId, FinancialStream? stream, CancellationToken ct = default);
    Task<IReadOnlyList<ReconciliationRecord>> GetReconciliationsAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<ReconciliationException>> GetExceptionsAsync(Guid reconciliationId, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialAuditRecord>> GetAuditAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialAuditRecord>> GetPlatformAuditAsync(CancellationToken ct = default);
}
