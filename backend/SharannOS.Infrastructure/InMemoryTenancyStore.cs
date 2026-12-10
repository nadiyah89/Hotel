using System.Collections.Concurrent;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Infrastructure;

// Temporary process-local adapter. It has no seed data and is not durable storage.
public sealed class InMemoryTenancyStore : ITenancyStore
{
    private readonly object platformGate = new();
    private readonly ConcurrentDictionary<Guid, Organization> organizations = new();
    private readonly ConcurrentDictionary<Guid, Property> properties = new();
    private readonly ConcurrentDictionary<Guid, StaffUser> staffUsers = new();
    private readonly ConcurrentDictionary<Guid, StaffMembership> memberships = new();
    private readonly ConcurrentDictionary<Guid, StaffPropertyAssignment> assignments = new();

    public Task<Organization?> GetOrganizationAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(organizations.GetValueOrDefault(id));
    public Task<Property?> GetPropertyAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(properties.GetValueOrDefault(id));
    public Task<StaffUser?> GetStaffUserAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(staffUsers.GetValueOrDefault(id));
    public Task<StaffMembership?> GetMembershipAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(memberships.GetValueOrDefault(id));
    public Task<StaffPropertyAssignment?> GetAssignmentAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(assignments.GetValueOrDefault(id));
    public Task<IReadOnlyList<StaffMembership>> GetMembershipsAsync(Guid staffUserId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StaffMembership>>(memberships.Values.Where(m => m.StaffUserId == staffUserId).ToArray());
    public Task<IReadOnlyList<StaffPropertyAssignment>> GetAssignmentsAsync(Guid membershipId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StaffPropertyAssignment>>(assignments.Values.Where(a => a.MembershipId == membershipId).ToArray());

    public Task AddOrganizationAsync(Organization organization, CancellationToken ct = default) => Add(organizations, organization.Id, organization);
    public Task AddPropertyAsync(Property property, CancellationToken ct = default) => Add(properties, property.Id, property);
    public Task AddMembershipAsync(StaffMembership membership, CancellationToken ct = default) => Add(memberships, membership.Id, membership);
    public Task AddAssignmentAsync(StaffPropertyAssignment assignment, CancellationToken ct = default) => Add(assignments, assignment.Id, assignment);

    private static Task Add<T>(ConcurrentDictionary<Guid, T> set, Guid id, T value)
    {
        if (!set.TryAdd(id, value)) throw new AppException(AppError.Conflict, "Record already exists.");
        return Task.CompletedTask;
    }

    // Internal adapter entry point for future secure Identity provisioning, never exposed by the API.
    public void AddProvisionedStaffUser(StaffUser user)
    {
        if (!staffUsers.TryAdd(user.Id, user)) throw new AppException(AppError.Conflict, "Staff user already exists.");
    }

    public void AddProvisionedPlatformMembership(StaffMembership membership)
    {
        lock (platformGate)
        {
            if (membership.Role != OfficialRole.SharannOSSuperAdmin ||
                memberships.Values.Any(x => x.Role == OfficialRole.SharannOSSuperAdmin) ||
                !memberships.TryAdd(membership.Id, membership))
                throw new AppException(AppError.Conflict, "Initial Super Admin is already provisioned or invalid.");
        }
    }
    public StaffMembership? GetInitialPlatformMembership()
    {
        lock (platformGate) return memberships.Values.FirstOrDefault(x => x.Role == OfficialRole.SharannOSSuperAdmin);
    }
    public void RemoveProvisionedStaffUser(Guid id) => staffUsers.TryRemove(id, out _);
}
