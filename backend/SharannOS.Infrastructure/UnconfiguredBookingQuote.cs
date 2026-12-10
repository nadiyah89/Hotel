using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Infrastructure;

// Pricing/tax rules and hold duration require business configuration; no invented default is used.
public sealed class UnconfiguredBookingQuote : IBookingQuoteProvider
{
    public Task<BookingPriceSnapshot> QuoteAsync(RatePlan ratePlan, DateOnly checkIn, DateOnly checkOut,
        int roomQuantity, CancellationToken ct = default) =>
        throw new AppException(AppError.Conflict, "Booking tax and charge rules are not configured.");
}

public sealed class UnconfiguredBookingHoldPolicy : IBookingHoldPolicy
{
    public DateTimeOffset ExpiresAtUtc() =>
        throw new AppException(AppError.Conflict, "Booking hold duration is not configured.");
}
