using SharannOS.Domain;

namespace SharannOS.Application;

public interface ITenancyStore
{
    Task<Organization?> GetOrganizationAsync(Guid id, CancellationToken ct = default);
    Task<Property?> GetPropertyAsync(Guid id, CancellationToken ct = default);
    Task<StaffUser?> GetStaffUserAsync(Guid id, CancellationToken ct = default);
    Task<StaffMembership?> GetMembershipAsync(Guid id, CancellationToken ct = default);
    Task<StaffPropertyAssignment?> GetAssignmentAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<StaffMembership>> GetMembershipsAsync(Guid staffUserId, CancellationToken ct = default);
    Task<IReadOnlyList<StaffPropertyAssignment>> GetAssignmentsAsync(Guid membershipId, CancellationToken ct = default);
    Task AddOrganizationAsync(Organization organization, CancellationToken ct = default);
    Task AddPropertyAsync(Property property, CancellationToken ct = default);
    Task AddMembershipAsync(StaffMembership membership, CancellationToken ct = default);
    Task AddAssignmentAsync(StaffPropertyAssignment assignment, CancellationToken ct = default);
}

public sealed record AuditEvent(DateTimeOffset OccurredAt, Guid ActorId, string Action, string Resource, Guid ResourceId);

public interface IAuditSink
{
    Task RecordAsync(AuditEvent auditEvent, CancellationToken ct = default);
}

public enum AppError { Forbidden, NotFound, Conflict, Invalid, Unavailable }

public sealed class AppException(AppError error, string message) : Exception(message)
{
    public AppError Error { get; } = error;
}
