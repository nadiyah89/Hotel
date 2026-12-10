using SharannOS.Domain;

namespace SharannOS.Application;

public sealed class StaffMembershipManagement(ITenancyStore store, StaffScopeAuthorizer access, IAuditSink audit)
{
    public async Task<StaffMembership> AddAsync(Guid actorId, Guid staffUserId, Guid organizationId,
        OfficialRole role, CancellationToken ct = default)
    {
        if (role is OfficialRole.Customer or OfficialRole.SharannOSSuperAdmin || !Enum.IsDefined(role))
            throw new AppException(AppError.Invalid, "This role cannot be assigned through organization membership management.");
        if (!await access.CanOrganizationAsync(actorId, organizationId, PermissionCodes.OrganizationStaffManage, ct))
            throw new AppException(AppError.Forbidden, "Staff management permission is required.");
        if ((await store.GetStaffUserAsync(staffUserId, ct))?.IsActive != true)
            throw new AppException(AppError.NotFound, "Active staff user not found.");
        if ((await store.GetMembershipsAsync(staffUserId, ct)).Any(m => m.IsActive && m.OrganizationId == organizationId))
            throw new AppException(AppError.Conflict, "An active membership already exists for this organization.");
        var membership = new StaffMembership(Guid.NewGuid(), staffUserId, organizationId, role);
        await store.AddMembershipAsync(membership, ct);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "membership.add", "membership", membership.Id), ct);
        return membership;
    }

    public async Task<StaffMembership> GetAsync(Guid actorId, Guid membershipId, CancellationToken ct = default)
    {
        var membership = await store.GetMembershipAsync(membershipId, ct)
            ?? throw new AppException(AppError.NotFound, "Membership not found.");
        if (membership.OrganizationId is not Guid orgId ||
            !await access.CanOrganizationAsync(actorId, orgId, PermissionCodes.OrganizationStaffManage, ct))
            throw new AppException(AppError.Forbidden, "Staff management permission is required.");
        return membership;
    }

    public async Task DeactivateAsync(Guid actorId, Guid membershipId, CancellationToken ct = default)
    {
        var membership = await GetAsync(actorId, membershipId, ct);
        membership.Deactivate();
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "membership.deactivate", "membership", membership.Id), ct);
    }

    public async Task<StaffPropertyAssignment> AssignPropertyAsync(Guid actorId, Guid membershipId,
        Guid propertyId, CancellationToken ct = default)
    {
        var membership = await GetAsync(actorId, membershipId, ct);
        if (!membership.IsActive || membership.Role is not (OfficialRole.HotelManager or OfficialRole.FrontDesk or OfficialRole.Accounts))
            throw new AppException(AppError.Invalid, "An active property-scoped membership is required.");
        var property = await store.GetPropertyAsync(propertyId, ct);
        if (property?.IsActive != true || property.OrganizationId != membership.OrganizationId)
            throw new AppException(AppError.Forbidden, "Property must be active and belong to the membership organization.");
        if ((await store.GetAssignmentsAsync(membershipId, ct)).Any(a => a.IsActive && a.PropertyId == propertyId))
            throw new AppException(AppError.Conflict, "An active property assignment already exists.");
        var assignment = new StaffPropertyAssignment(Guid.NewGuid(), membershipId, propertyId);
        await store.AddAssignmentAsync(assignment, ct);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "assignment.add", "assignment", assignment.Id), ct);
        return assignment;
    }

    public async Task DeactivateAssignmentAsync(Guid actorId, Guid assignmentId, CancellationToken ct = default)
    {
        var assignment = await store.GetAssignmentAsync(assignmentId, ct)
            ?? throw new AppException(AppError.NotFound, "Assignment not found.");
        await GetAsync(actorId, assignment.MembershipId);
        assignment.Deactivate();
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "assignment.deactivate", "assignment", assignment.Id), ct);
    }
}
