using SharannOS.Domain;

namespace SharannOS.Application;

public sealed class OrganizationManagement(ITenancyStore store, StaffScopeAuthorizer access, IAuditSink audit)
{
    public async Task<Organization> CreateAsync(Guid actorId, string name, CancellationToken ct = default)
    {
        if (!await access.CanPlatformAsync(actorId, PermissionCodes.PlatformOrganizationManage, ct))
            throw new AppException(AppError.Forbidden, "Platform organization permission is required.");
        var organization = new Organization(Guid.NewGuid(), name);
        await store.AddOrganizationAsync(organization, ct);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "organization.create", "organization", organization.Id), ct);
        return organization;
    }

    public async Task<Organization> GetAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        if (!await access.CanOrganizationAsync(actorId, id, PermissionCodes.OrganizationRead, ct))
            throw new AppException(AppError.Forbidden, "Organization access is denied.");
        return await store.GetOrganizationAsync(id, ct) ?? throw new AppException(AppError.NotFound, "Organization not found.");
    }

    public async Task<Property> CreatePropertyAsync(Guid actorId, Guid organizationId, string name, CancellationToken ct = default)
    {
        // A manager cannot create an unassigned property; organization ownership is required.
        if (!await access.CanOrganizationAsync(actorId, organizationId, PermissionCodes.OrganizationManage, ct))
            throw new AppException(AppError.Forbidden, "Organization management permission is required.");
        var property = new Property(Guid.NewGuid(), organizationId, name);
        await store.AddPropertyAsync(property, ct);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "property.create", "property", property.Id), ct);
        return property;
    }

    public async Task<Property> GetPropertyAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        if (!await access.CanPropertyAsync(actorId, propertyId, PermissionCodes.PropertyRead, ct))
            throw new AppException(AppError.Forbidden, "Property access is denied.");
        return await store.GetPropertyAsync(propertyId, ct) ?? throw new AppException(AppError.NotFound, "Property not found.");
    }

    public async Task<Property> SubmitPropertyForApprovalAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        if (!await access.CanPropertyAsync(actorId, propertyId, PermissionCodes.PropertySubmitApproval, ct))
            throw new AppException(AppError.Forbidden, "Property submission is denied.");
        var property = await store.GetPropertyAsync(propertyId, ct) ?? throw new AppException(AppError.NotFound, "Property not found.");
        if (property.PublicationStatus != PropertyPublicationStatus.Draft)
            throw new AppException(AppError.Conflict, "Only draft properties can be submitted.");
        property.SetPublicationStatus(PropertyPublicationStatus.PendingApproval);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "property.submitApproval", "property", propertyId), ct);
        return property;
    }

    public async Task<Property> ApprovePropertyAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        if (!await access.CanPlatformAsync(actorId, PermissionCodes.PlatformPropertyApprove, ct))
            throw new AppException(AppError.Forbidden, "Platform property approval is required.");
        var property = await store.GetPropertyAsync(propertyId, ct) ?? throw new AppException(AppError.NotFound, "Property not found.");
        if (property.PublicationStatus != PropertyPublicationStatus.PendingApproval)
            throw new AppException(AppError.Conflict, "Only submitted properties can be approved.");
        property.SetPublicationStatus(PropertyPublicationStatus.Approved);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "property.approve", "property", propertyId), ct);
        return property;
    }

    public async Task<Property> PublishPropertyAsync(Guid actorId, Guid propertyId, CancellationToken ct = default)
    {
        if (!await access.CanPlatformAsync(actorId, PermissionCodes.PlatformPropertyApprove, ct))
            throw new AppException(AppError.Forbidden, "Platform property approval is required.");
        var property = await store.GetPropertyAsync(propertyId, ct) ?? throw new AppException(AppError.NotFound, "Property not found.");
        if (property.PublicationStatus != PropertyPublicationStatus.Approved)
            throw new AppException(AppError.Conflict, "Only approved properties can be published.");
        property.SetPublicationStatus(PropertyPublicationStatus.Published);
        await audit.RecordAsync(new(DateTimeOffset.UtcNow, actorId, "property.publish", "property", propertyId), ct);
        return property;
    }
}
