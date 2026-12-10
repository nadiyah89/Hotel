using SharannOS.Domain;

namespace SharannOS.Application;

public sealed class FinanceManagement(IFinanceRepository finance, BookingManagement bookings,
    StaffScopeAuthorizer access, ITenancyStore tenancy)
{
    public async Task<CustomerPayment> GetOwnPaymentForBookingAsync(string uid, Guid bookingId, CancellationToken ct = default)
    {
        var booking = await bookings.GetForCustomerAsync(uid, bookingId, ct);
        return await PaymentForBookingAsync(booking, ct);
    }
    public async Task<CustomerPayment> GetStaffPaymentForBookingAsync(Guid staffId, Guid bookingId, CancellationToken ct = default)
    {
        var booking = await bookings.GetForStaffAsync(staffId, bookingId, PermissionCodes.CustomerPaymentRead, ct);
        return await PaymentForBookingAsync(booking, ct);
    }
    private async Task<CustomerPayment> PaymentForBookingAsync(Booking booking, CancellationToken ct)
    {
        if (booking.PaymentMode != BookingPaymentMode.Online)
            throw new AppException(AppError.NotFound, "Pay at Hotel has no online customer payment.");
        var payment = await finance.GetPaymentForBookingAsync(booking.Id, ct);
        if (payment is not null) return payment;
        if (booking.Status != BookingStatus.PendingOnlinePayment)
            throw new AppException(AppError.NotFound, "Online payment record not found.");
        return await finance.EnsureCustomerPaymentAsync(booking, ct);
    }
    public async Task<IReadOnlyList<PaymentAttempt>> GetOwnAttemptsAsync(string uid, Guid bookingId, CancellationToken ct = default) =>
        await finance.GetAttemptsAsync((await GetOwnPaymentForBookingAsync(uid, bookingId, ct)).Id, ct);
    public async Task<IReadOnlyList<ProviderPaymentEvent>> GetStaffProviderEventsAsync(Guid staffId, Guid bookingId, CancellationToken ct = default) =>
        await finance.GetProviderEventsAsync((await GetStaffPaymentForBookingAsync(staffId, bookingId, ct)).Id, ct);

    public async Task<RefundRequest> RequestRefundAsync(Guid staffId, Guid paymentId, Money amount,
        string reason, string key, CancellationToken ct = default)
    {
        var payment = await finance.GetCustomerPaymentAsync(paymentId, ct)
            ?? throw new AppException(AppError.NotFound, "Payment not found.");
        if (!await access.CanPropertyAsync(staffId, payment.PropertyId, PermissionCodes.RefundRequest, ct))
            throw new AppException(AppError.Forbidden, "Refund request access denied.");
        return await finance.AddRefundIdempotentAsync(payment, amount, reason, key, staffId, ct);
    }
    public async Task<IReadOnlyList<RefundRequest>> GetOwnRefundsAsync(string uid, Guid bookingId, CancellationToken ct = default)
    {
        var payment = await GetOwnPaymentForBookingAsync(uid, bookingId, ct);
        return await finance.GetRefundsForPaymentAsync(payment.Id, ct);
    }
    public async Task<IReadOnlyList<RefundRequest>> GetStaffRefundsAsync(Guid staffId, Guid bookingId, CancellationToken ct = default)
    {
        var payment = await GetStaffPaymentForBookingAsync(staffId, bookingId, ct);
        return await finance.GetRefundsForPaymentAsync(payment.Id, ct);
    }
    public async Task<RefundRequest> DecideRefundAsync(Guid superAdminId, Guid refundId,
        bool approve, string reason, CancellationToken ct = default)
    {
        if (!await access.CanPlatformAsync(superAdminId, PermissionCodes.RefundApprove, ct))
            throw new AppException(AppError.Forbidden, "Only audited Super Admin may decide refunds.");
        return await finance.ApproveRefundAsync(refundId, superAdminId, approve, reason, ct);
    }
    public async Task<SubscriptionPlan> DraftPlanAsync(Guid superAdminId, string name, string key, CancellationToken ct = default)
    {
        if (!await access.CanPlatformAsync(superAdminId, PermissionCodes.SubscriptionManage, ct))
            throw new AppException(AppError.Forbidden, "Plan management denied.");
        return await finance.AddDraftPlanAsync(name, key, superAdminId, ct);
    }
    public async Task<IReadOnlyList<SubscriptionPlan>> GetPlansAsync(Guid staffId, Guid organizationId, CancellationToken ct = default)
    {
        await RequireOrganizationAsync(staffId, organizationId, PermissionCodes.SubscriptionRead, ct);
        return await finance.GetPlansAsync(ct);
    }
    public async Task<(IReadOnlyList<OrganizationSubscription> Subscriptions,
        IReadOnlyList<SubscriptionInvoice> Invoices, IReadOnlyList<SubscriptionPayment> Payments)>
        GetSubscriptionRecordsAsync(Guid staffId, Guid organizationId, CancellationToken ct = default)
    {
        await RequireOrganizationAsync(staffId, organizationId, PermissionCodes.SubscriptionRead, ct);
        return (await finance.GetSubscriptionsAsync(organizationId, ct),
            await finance.GetSubscriptionInvoicesAsync(organizationId, ct),
            await finance.GetSubscriptionPaymentsAsync(organizationId, ct));
    }
    public async Task<IReadOnlyList<HotelBookingFee>> GetBookingFeesAsync(Guid staffId, Guid propertyId, CancellationToken ct = default)
    {
        if (!await access.CanPropertyAsync(staffId, propertyId, PermissionCodes.BookingFeeRead, ct))
            throw new AppException(AppError.Forbidden, "Booking-fee access denied.");
        return await finance.GetBookingFeesAsync(propertyId, ct);
    }
    public async Task<(IReadOnlyList<BookingFeeInvoice> Invoices,
        IReadOnlyList<BookingFeeSettlement> Settlements)> GetBookingFeeRecordsAsync(Guid staffId,
        Guid organizationId, CancellationToken ct = default)
    {
        await RequireOrganizationAsync(staffId, organizationId, PermissionCodes.BookingFeeRead, ct);
        return (await finance.GetBookingFeeInvoicesAsync(organizationId, ct),
            await finance.GetBookingFeeSettlementsAsync(organizationId, ct));
    }
    public async Task<IReadOnlyList<FinancialLedgerEntry>> GetLedgerAsync(Guid staffId,
        Guid organizationId, FinancialStream? stream, CancellationToken ct = default)
    {
        await RequireOrganizationAsync(staffId, organizationId, PermissionCodes.FinanceReconcile, ct);
        return await finance.GetLedgerAsync(organizationId, stream, ct);
    }
    public async Task<IReadOnlyList<FinancialLedgerEntry>> GetPropertyLedgerAsync(Guid staffId,
        Guid propertyId, FinancialStream? stream, CancellationToken ct = default)
    {
        if (!await access.CanPropertyAsync(staffId, propertyId, PermissionCodes.FinanceReconcile, ct))
            throw new AppException(AppError.Forbidden, "Property finance access denied.");
        var property = await tenancy.GetPropertyAsync(propertyId, ct)
            ?? throw new AppException(AppError.NotFound, "Property not found.");
        return (await finance.GetLedgerAsync(property.OrganizationId, stream, ct))
            .Where(x => x.PropertyId == propertyId).ToArray();
    }
    public async Task<IReadOnlyList<ReconciliationRecord>> GetReconciliationsAsync(Guid staffId,
        Guid organizationId, CancellationToken ct = default)
    {
        await RequireOrganizationAsync(staffId, organizationId, PermissionCodes.FinanceReconcile, ct);
        return await finance.GetReconciliationsAsync(organizationId, ct);
    }
    public async Task<IReadOnlyList<ReconciliationException>> GetExceptionsAsync(Guid staffId,
        Guid organizationId, Guid reconciliationId, CancellationToken ct = default)
    {
        var records = await GetReconciliationsAsync(staffId, organizationId, ct);
        if (!records.Any(x => x.Id == reconciliationId)) throw new AppException(AppError.NotFound, "Reconciliation not found.");
        return await finance.GetExceptionsAsync(reconciliationId, ct);
    }
    public async Task<IReadOnlyList<FinancialAuditRecord>> GetAuditAsync(Guid staffId,
        Guid organizationId, CancellationToken ct = default)
    {
        await RequireOrganizationAsync(staffId, organizationId, PermissionCodes.FinanceReconcile, ct);
        return await finance.GetAuditAsync(organizationId, ct);
    }
    public async Task<IReadOnlyList<FinancialAuditRecord>> GetPlatformAuditAsync(Guid staffId, CancellationToken ct = default)
    {
        if (!await access.CanPlatformAsync(staffId, PermissionCodes.PlatformFinanceRead, ct))
            throw new AppException(AppError.Forbidden, "Platform finance audit access denied.");
        return await finance.GetPlatformAuditAsync(ct);
    }
    private async Task RequireOrganizationAsync(Guid staffId, Guid organizationId, string permission, CancellationToken ct)
    {
        if (!await access.CanOrganizationAsync(staffId, organizationId, permission, ct))
            throw new AppException(AppError.Forbidden, "Organization finance access denied.");
        if (await access.CanPlatformAsync(staffId, permission, ct)) return;
        var memberships = await tenancy.GetMembershipsAsync(staffId, ct);
        if (!memberships.Any(x => x.IsActive && x.OrganizationId == organizationId &&
            x.Role == OfficialRole.OrganizationAdmin))
            throw new AppException(AppError.Forbidden, "Organization-wide finance access requires Organization Admin.");
    }
}
