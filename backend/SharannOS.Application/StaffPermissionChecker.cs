using SharannOS.Domain;

namespace SharannOS.Application;

// Endpoint permission precheck. Resource-specific use cases still enforce organization and property scope.
public sealed class StaffPermissionChecker(ITenancyStore tenancy)
{
    public async Task<bool> HasAsync(Guid staffId, string permission, CancellationToken ct = default)
    {
        if ((await tenancy.GetStaffUserAsync(staffId, ct))?.IsActive != true) return false;
        foreach (var membership in await tenancy.GetMembershipsAsync(staffId, ct))
        {
            if (!membership.IsActive || !RolePermissions.Has(membership.Role, permission)) continue;
            if (membership.Role == OfficialRole.SharannOSSuperAdmin) return true;
            if (membership.OrganizationId is Guid organizationId &&
                (await tenancy.GetOrganizationAsync(organizationId, ct))?.IsActive == true) return true;
        }
        return false;
    }
}
