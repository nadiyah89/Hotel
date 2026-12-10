using System.Security.Claims;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Api;

public sealed record RefundRequestInput(Guid PaymentId, Money Amount, string Reason, string IdempotencyKey);
public sealed record RefundDecisionInput(bool Approve, string Reason);
public sealed record DraftSubscriptionPlanInput(string Name, string IdempotencyKey);
public sealed record SubscriptionRecordsResponse(IReadOnlyList<OrganizationSubscription> Subscriptions,
    IReadOnlyList<SubscriptionInvoice> Invoices, IReadOnlyList<SubscriptionPayment> Payments);
public sealed record BookingFeeRecordsResponse(IReadOnlyList<BookingFeeInvoice> Invoices,
    IReadOnlyList<BookingFeeSettlement> Settlements);

public static class FinanceEndpoints
{
    public static void MapFinanceEndpoints(this WebApplication app)
    {
        var customer = app.MapGroup("/api/v1/customer/bookings/{bookingId:guid}")
            .RequireAuthorization("CustomerOnly").WithTags("Customer payment records");
        customer.MapGet("/payment", async (Guid bookingId, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetOwnPaymentForBookingAsync(CustomerUid(http), bookingId, ct)))
            .WithName("GetOwnCustomerPayment").Produces<CustomerPayment>();
        customer.MapGet("/payment/attempts", async (Guid bookingId, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetOwnAttemptsAsync(CustomerUid(http), bookingId, ct)))
            .WithName("GetOwnPaymentAttempts").Produces<IReadOnlyList<PaymentAttempt>>();
        customer.MapGet("/refunds", async (Guid bookingId, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetOwnRefundsAsync(CustomerUid(http), bookingId, ct)))
            .WithName("GetOwnRefundRequests").Produces<IReadOnlyList<RefundRequest>>();

        var staff = app.MapGroup("/api/v1").RequireAuthorization("StaffOnly").WithTags("Finance");
        staff.MapGet("/bookings/{bookingId:guid}/payment", async (Guid bookingId, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetStaffPaymentForBookingAsync(StaffId(http), bookingId, ct)))
            .WithName("GetStaffCustomerPayment").Produces<CustomerPayment>();
        staff.MapGet("/bookings/{bookingId:guid}/payment/provider-events", async (Guid bookingId, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetStaffProviderEventsAsync(StaffId(http), bookingId, ct)))
            .WithName("GetStaffProviderPaymentEvents").Produces<IReadOnlyList<ProviderPaymentEvent>>();
        staff.MapPost("/refunds", async (RefundRequestInput input, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.RequestRefundAsync(StaffId(http), input.PaymentId, input.Amount,
                input.Reason, input.IdempotencyKey, ct)))
            .WithSummary("Request a refund only against verified captured funds; no submission occurs")
            .WithName("RequestCustomerRefund").Produces<RefundRequest>();
        staff.MapGet("/bookings/{bookingId:guid}/refunds", async (Guid bookingId, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetStaffRefundsAsync(StaffId(http), bookingId, ct)))
            .WithName("GetStaffRefundRequests").Produces<IReadOnlyList<RefundRequest>>();
        staff.MapPost("/refunds/{refundId:guid}/decision", async (Guid refundId,
            RefundDecisionInput input, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.DecideRefundAsync(StaffId(http), refundId, input.Approve, input.Reason, ct)))
            .WithSummary("Audited Super Admin approval or rejection; provider refund submission is disabled")
            .WithName("DecideCustomerRefund").Produces<RefundRequest>();

        staff.MapPost("/subscription-plans/drafts", async (DraftSubscriptionPlanInput input,
            HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.DraftPlanAsync(StaffId(http), input.Name, input.IdempotencyKey, ct)))
            .WithSummary("Create an unpriced, inactive plan draft; no subscriptions or invoices are generated")
            .WithName("DraftSubscriptionPlan").Produces<SubscriptionPlan>();
        staff.MapGet("/organizations/{organizationId:guid}/subscription-plans", async (Guid organizationId,
            HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetPlansAsync(StaffId(http), organizationId, ct)))
            .WithName("ListSubscriptionPlans").Produces<IReadOnlyList<SubscriptionPlan>>();
        staff.MapGet("/organizations/{organizationId:guid}/subscriptions", async (Guid organizationId,
            HttpContext http, FinanceManagement finance, CancellationToken ct) =>
        {
            var records = await finance.GetSubscriptionRecordsAsync(StaffId(http), organizationId, ct);
            return Results.Ok(new SubscriptionRecordsResponse(records.Subscriptions, records.Invoices, records.Payments));
        }).WithName("GetOrganizationSubscriptionRecords").Produces<SubscriptionRecordsResponse>();
        staff.MapGet("/properties/{propertyId:guid}/booking-fees", async (Guid propertyId,
            HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetBookingFeesAsync(StaffId(http), propertyId, ct)))
            .WithName("GetPropertyBookingFees").Produces<IReadOnlyList<HotelBookingFee>>();
        staff.MapGet("/organizations/{organizationId:guid}/booking-fee-records", async (Guid organizationId,
            HttpContext http, FinanceManagement finance, CancellationToken ct) =>
        {
            var records = await finance.GetBookingFeeRecordsAsync(StaffId(http), organizationId, ct);
            return Results.Ok(new BookingFeeRecordsResponse(records.Invoices, records.Settlements));
        }).WithName("GetOrganizationBookingFeeRecords").Produces<BookingFeeRecordsResponse>();

        staff.MapGet("/organizations/{organizationId:guid}/finance/ledger", async (Guid organizationId,
            FinancialStream? stream, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetLedgerAsync(StaffId(http), organizationId, stream, ct)))
            .WithName("GetOrganizationFinanceLedger").Produces<IReadOnlyList<FinancialLedgerEntry>>();
        staff.MapGet("/properties/{propertyId:guid}/finance/ledger", async (Guid propertyId,
            FinancialStream? stream, HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetPropertyLedgerAsync(StaffId(http), propertyId, stream, ct)))
            .WithName("GetPropertyFinanceLedger").Produces<IReadOnlyList<FinancialLedgerEntry>>();
        staff.MapGet("/organizations/{organizationId:guid}/finance/reconciliations", async (Guid organizationId,
            HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetReconciliationsAsync(StaffId(http), organizationId, ct)))
            .WithName("GetOrganizationReconciliations").Produces<IReadOnlyList<ReconciliationRecord>>();
        staff.MapGet("/organizations/{organizationId:guid}/finance/reconciliations/{reconciliationId:guid}/exceptions",
            async (Guid organizationId, Guid reconciliationId, HttpContext http,
                FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetExceptionsAsync(StaffId(http), organizationId, reconciliationId, ct)))
            .WithName("GetReconciliationExceptions").Produces<IReadOnlyList<ReconciliationException>>();
        staff.MapGet("/organizations/{organizationId:guid}/finance/audit", async (Guid organizationId,
            HttpContext http, FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetAuditAsync(StaffId(http), organizationId, ct)))
            .WithName("GetOrganizationFinanceAudit").Produces<IReadOnlyList<FinancialAuditRecord>>();
        staff.MapGet("/platform/finance/audit", async (HttpContext http,
            FinanceManagement finance, CancellationToken ct) =>
            Results.Ok(await finance.GetPlatformAuditAsync(StaffId(http), ct)))
            .WithName("GetPlatformFinanceAudit").Produces<IReadOnlyList<FinancialAuditRecord>>();
    }
    private static Guid StaffId(HttpContext http) =>
        Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id : throw new AppException(AppError.Forbidden, "Staff identity required.");
    private static string CustomerUid(HttpContext http) =>
        http.User.FindFirstValue("firebase_uid")
            ?? throw new AppException(AppError.Forbidden, "Customer identity required.");
}
