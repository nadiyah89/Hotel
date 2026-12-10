using SharannOS.Domain;

namespace SharannOS.Application;

public sealed class StaffScopeAuthorizer(ITenancyStore store, IAuditSink audit)
{
    public async Task<bool> CanPlatformAsync(Guid actorId, string permission, CancellationToken ct = default)
    {
        if (!RolePermissions.Has(OfficialRole.SharannOSSuperAdmin, permission)) return false;
        var user = await store.GetStaffUserAsync(actorId, ct);
        if (user?.IsActive != true) return false;
        var memberships = await store.GetMembershipsAsync(actorId, ct);
        if (!memberships.Any(m => m.IsActive && m.Role == OfficialRole.SharannOSSuperAdmin)) return false;
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "platform.access", permission, Guid.Empty), ct);
        return true;
    }

    public async Task<bool> CanOrganizationAsync(Guid actorId, Guid organizationId, string permission, CancellationToken ct = default)
    {
        var organization = await store.GetOrganizationAsync(organizationId, ct);
        if (organization?.IsActive != true) return false;
        if (await CanPlatformAsync(actorId, permission, ct)) return true;
        var user = await store.GetStaffUserAsync(actorId, ct);
        if (user?.IsActive != true) return false;
        var memberships = await store.GetMembershipsAsync(actorId, ct);
        return memberships.Any(m => m.IsActive && m.OrganizationId == organizationId &&
            RolePermissions.Has(m.Role, permission));
    }

    public async Task<bool> CanPropertyAsync(Guid actorId, Guid propertyId, string permission, CancellationToken ct = default)
    {
        var property = await store.GetPropertyAsync(propertyId, ct);
        if (property?.IsActive != true ||
            (await store.GetOrganizationAsync(property.OrganizationId, ct))?.IsActive != true) return false;
        if (await CanPlatformAsync(actorId, permission, ct)) return true;
        var user = await store.GetStaffUserAsync(actorId, ct);
        if (user?.IsActive != true) return false;
        var memberships = await store.GetMembershipsAsync(actorId, ct);
        foreach (var membership in memberships.Where(m => m.IsActive && m.OrganizationId == property.OrganizationId &&
                     RolePermissions.Has(m.Role, permission)))
        {
            if (membership.Role == OfficialRole.OrganizationAdmin) return true;
            if (membership.Role is OfficialRole.HotelManager or OfficialRole.FrontDesk or OfficialRole.Accounts)
            {
                var assignments = await store.GetAssignmentsAsync(membership.Id, ct);
                if (assignments.Any(a => a.IsActive && a.PropertyId == propertyId)) return true;
            }
        }
        return false;
    }
}
