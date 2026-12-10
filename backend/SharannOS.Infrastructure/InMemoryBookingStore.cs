using System.Collections.Concurrent;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Infrastructure;

public sealed class InMemoryBookingStore : IBookingRepository, IStayRepository
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, Booking> bookings = [];
    private readonly Dictionary<Guid, StayRecord> stays = [];
    private readonly Dictionary<(string Scope, string Key), (string Fingerprint, Guid BookingId)> idempotency = [];
    private readonly ConcurrentDictionary<(string Scope, string Key), SemaphoreSlim> keyLocks = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> bookingLocks = new();

    public Task<Booking?> GetAsync(Guid id, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult(bookings.GetValueOrDefault(id));
    }

    public Task<IReadOnlyList<Booking>> GetForCustomerAsync(Guid customerId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<Booking>>(bookings.Values.Where(x => x.CustomerId == customerId).ToArray());
    }

    public Task<IReadOnlyList<Booking>> GetForPropertyAsync(Guid propertyId, CancellationToken ct = default)
    {
        lock (gate) return Task.FromResult<IReadOnlyList<Booking>>(bookings.Values.Where(x => x.PropertyId == propertyId).ToArray());
    }

    public async Task<Booking> CreateIdempotentAsync(string scope, string key, string fingerprint,
        Func<Task<Booking>> create, CancellationToken ct = default)
    {
        var pair = (scope, key);
        var semaphore = keyLocks.GetOrAdd(pair, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(ct);
        try
        {
            lock (gate)
            {
                if (idempotency.TryGetValue(pair, out var prior))
                {
                    if (prior.Fingerprint != fingerprint)
                        throw new AppException(AppError.Conflict, "Idempotency key was used for a different request.");
                    return bookings[prior.BookingId];
                }
            }
            var booking = await create();
            lock (gate)
            {
                bookings.Add(booking.Id, booking);
                idempotency.Add(pair, (fingerprint, booking.Id));
            }
            return booking;
        }
        finally { semaphore.Release(); }
    }

    public Task SaveAsync(Booking booking, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!bookings.ContainsKey(booking.Id)) throw new AppException(AppError.NotFound, "Booking not found.");
            bookings[booking.Id] = booking;
            return Task.CompletedTask;
        }
    }

    public async Task<T> ExecuteLockedAsync<T>(Guid bookingId, Func<Task<T>> action, CancellationToken ct = default)
    {
        var semaphore = bookingLocks.GetOrAdd(bookingId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(ct);
        try { return await action(); }
        finally { semaphore.Release(); }
    }

    Task<StayRecord?> IStayRepository.GetAsync(Guid bookingId, CancellationToken ct)
    {
        lock (gate) return Task.FromResult(stays.GetValueOrDefault(bookingId));
    }

    public Task AddAsync(StayRecord stay, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!stays.TryAdd(stay.BookingId, stay)) throw new AppException(AppError.Conflict, "Stay already exists.");
            return Task.CompletedTask;
        }
    }

    public Task SaveAsync(StayRecord stay, CancellationToken ct = default)
    {
        lock (gate)
        {
            if (!stays.ContainsKey(stay.BookingId)) throw new AppException(AppError.NotFound, "Stay not found.");
            stays[stay.BookingId] = stay;
            return Task.CompletedTask;
        }
    }
}
