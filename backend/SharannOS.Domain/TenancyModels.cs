namespace SharannOS.Domain;

public sealed class Organization(Guid id, string name)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Organization ID is required.");
    public string Name { get; private set; } = RequireName(name);
    public bool IsActive { get; private set; } = true;

    public void Rename(string name) => Name = RequireName(name);
    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;

    private static string RequireName(string name) =>
        !string.IsNullOrWhiteSpace(name) ? name.Trim() : throw new ArgumentException("Name is required.");
}

public sealed class Property(Guid id, Guid organizationId, string name)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Property ID is required.");
    public Guid OrganizationId { get; } = organizationId != Guid.Empty ? organizationId : throw new ArgumentException("Organization ID is required.");
    public string Name { get; private set; } = !string.IsNullOrWhiteSpace(name) ? name.Trim() : throw new ArgumentException("Name is required.");
    public bool IsActive { get; private set; } = true;
    public PropertyPublicationStatus PublicationStatus { get; private set; } = PropertyPublicationStatus.Draft;

    public void Deactivate() => IsActive = false;
    // Publication transitions are authorized by the application use case.
    public void SetPublicationStatus(PropertyPublicationStatus status) =>
        PublicationStatus = Enum.IsDefined(status) ? status : throw new ArgumentException("Invalid publication status.");
}

public enum PropertyPublicationStatus { Draft, PendingApproval, Approved, Published }

// Domain staff profile; the linked ASP.NET Core Identity credential record uses the same GUID.
public sealed class StaffUser(Guid id, string email, string displayName)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Staff user ID is required.");
    public string Email { get; } = !string.IsNullOrWhiteSpace(email) ? email.Trim() : throw new ArgumentException("Email is required.");
    public string DisplayName { get; } = !string.IsNullOrWhiteSpace(displayName) ? displayName.Trim() : throw new ArgumentException("Display name is required.");
    public bool IsActive { get; private set; } = true;

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}

public sealed class StaffMembership
{
    public Guid Id { get; }
    public Guid StaffUserId { get; }
    public Guid? OrganizationId { get; }
    public OfficialRole Role { get; }
    public bool IsActive { get; private set; } = true;

    public StaffMembership(Guid id, Guid staffUserId, Guid? organizationId, OfficialRole role)
    {
        if (id == Guid.Empty || staffUserId == Guid.Empty) throw new ArgumentException("IDs are required.");
        if (!Enum.IsDefined(role) || role == OfficialRole.Customer) throw new ArgumentException("Customer is not a staff membership role.");
        if ((role == OfficialRole.SharannOSSuperAdmin) != (organizationId is null))
            throw new ArgumentException("Only Super Admin has platform scope; other staff require an organization.");
        if (organizationId == Guid.Empty) throw new ArgumentException("Organization ID is required.");
        Id = id;
        StaffUserId = staffUserId;
        OrganizationId = organizationId;
        Role = role;
    }

    public void Deactivate() => IsActive = false;
}

public sealed class StaffPropertyAssignment(Guid id, Guid membershipId, Guid propertyId)
{
    public Guid Id { get; } = id != Guid.Empty ? id : throw new ArgumentException("Assignment ID is required.");
    public Guid MembershipId { get; } = membershipId != Guid.Empty ? membershipId : throw new ArgumentException("Membership ID is required.");
    public Guid PropertyId { get; } = propertyId != Guid.Empty ? propertyId : throw new ArgumentException("Property ID is required.");
    public bool IsActive { get; private set; } = true;

    public void Deactivate() => IsActive = false;
}
