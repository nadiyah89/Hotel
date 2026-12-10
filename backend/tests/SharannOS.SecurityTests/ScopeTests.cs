using SharannOS.Application;
using SharannOS.Domain;
using SharannOS.Infrastructure;

namespace SharannOS.SecurityTests;

public sealed class ScopeTests
{
    [Fact]
    public void OnlySixRolesExistAndCustomerCannotBeStaff()
    {
        Assert.Equal(6, Enum.GetValues<OfficialRole>().Length);
        Assert.True(RolePermissions.Has(OfficialRole.FrontDesk, PermissionCodes.BookingCreateStaff));
        Assert.False(RolePermissions.Has(OfficialRole.FrontDesk, PermissionCodes.BookingCancelStaff));
        Assert.False(RolePermissions.Has(OfficialRole.Accounts, PermissionCodes.BookingModify));
        Assert.True(RolePermissions.Has(OfficialRole.SharannOSSuperAdmin, PermissionCodes.RefundApprove));
        Assert.False(RolePermissions.Has(OfficialRole.OrganizationAdmin, PermissionCodes.RefundApprove));
        Assert.Throws<ArgumentException>(() => new StaffMembership(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OfficialRole.Customer));
    }

    [Fact]
    public async Task OrganizationAdminCannotCrossOrganizationsAndInactiveMembershipLosesAccess()
    {
        var (store, audit, access) = Setup();
        var first = new Organization(Guid.NewGuid(), "First");
        var second = new Organization(Guid.NewGuid(), "Second");
        await store.AddOrganizationAsync(first);
        await store.AddOrganizationAsync(second);
        var user = new StaffUser(Guid.NewGuid(), "admin@example.test", "Admin");
        store.AddProvisionedStaffUser(user);
        var membership = new StaffMembership(Guid.NewGuid(), user.Id, first.Id, OfficialRole.OrganizationAdmin);
        await store.AddMembershipAsync(membership);

        Assert.True(await access.CanOrganizationAsync(user.Id, first.Id, PermissionCodes.OrganizationManage));
        Assert.False(await access.CanOrganizationAsync(user.Id, second.Id, PermissionCodes.OrganizationManage));
        membership.Deactivate();
        Assert.False(await access.CanOrganizationAsync(user.Id, first.Id, PermissionCodes.OrganizationManage));
        Assert.Empty(audit.Events);
    }

    [Fact]
    public async Task PropertyAssignmentMustBeActiveAndInSameOrganization()
    {
        var (store, audit, access) = Setup();
        var first = new Organization(Guid.NewGuid(), "First");
        var second = new Organization(Guid.NewGuid(), "Second");
        await store.AddOrganizationAsync(first);
        await store.AddOrganizationAsync(second);
        var assigned = new Property(Guid.NewGuid(), first.Id, "Assigned");
        var unassigned = new Property(Guid.NewGuid(), first.Id, "Unassigned");
        var other = new Property(Guid.NewGuid(), second.Id, "Other");
        await store.AddPropertyAsync(assigned);
        await store.AddPropertyAsync(unassigned);
        await store.AddPropertyAsync(other);
        var user = new StaffUser(Guid.NewGuid(), "frontdesk@example.test", "Front Desk");
        store.AddProvisionedStaffUser(user);
        var membership = new StaffMembership(Guid.NewGuid(), user.Id, first.Id, OfficialRole.FrontDesk);
        await store.AddMembershipAsync(membership);
        var assignment = new StaffPropertyAssignment(Guid.NewGuid(), membership.Id, assigned.Id);
        await store.AddAssignmentAsync(assignment);

        Assert.True(await access.CanPropertyAsync(user.Id, assigned.Id, PermissionCodes.BookingCreateStaff));
        Assert.False(await access.CanPropertyAsync(user.Id, unassigned.Id, PermissionCodes.BookingCreateStaff));
        Assert.False(await access.CanPropertyAsync(user.Id, other.Id, PermissionCodes.BookingCreateStaff));
        var admin = new StaffUser(Guid.NewGuid(), "admin@example.test", "Admin");
        store.AddProvisionedStaffUser(admin);
        await store.AddMembershipAsync(new StaffMembership(Guid.NewGuid(), admin.Id, first.Id, OfficialRole.OrganizationAdmin));
        var management = new StaffMembershipManagement(store, access, audit);
        var crossOrg = await Assert.ThrowsAsync<AppException>(() =>
            management.AssignPropertyAsync(admin.Id, membership.Id, other.Id));
        Assert.Equal(AppError.Forbidden, crossOrg.Error);
        assignment.Deactivate();
        Assert.False(await access.CanPropertyAsync(user.Id, assigned.Id, PermissionCodes.BookingCreateStaff));
    }

    [Fact]
    public async Task PlatformAccessIsAuditedAndOrganizationAdminCannotGrantPlatformRole()
    {
        var (store, audit, access) = Setup();
        var organization = new Organization(Guid.NewGuid(), "First");
        await store.AddOrganizationAsync(organization);
        var super = new StaffUser(Guid.NewGuid(), "super@example.test", "Super");
        store.AddProvisionedStaffUser(super);
        store.AddProvisionedPlatformMembership(new StaffMembership(Guid.NewGuid(), super.Id, null, OfficialRole.SharannOSSuperAdmin));
        Assert.True(await access.CanOrganizationAsync(super.Id, organization.Id, PermissionCodes.OrganizationManage));
        Assert.Contains(audit.Events, item => item.Action == "platform.access" && item.ActorId == super.Id);

        var admin = new StaffUser(Guid.NewGuid(), "admin@example.test", "Admin");
        store.AddProvisionedStaffUser(admin);
        await store.AddMembershipAsync(new StaffMembership(Guid.NewGuid(), admin.Id, organization.Id, OfficialRole.OrganizationAdmin));
        var service = new StaffMembershipManagement(store, access, audit);
        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.AddAsync(admin.Id, super.Id, organization.Id, OfficialRole.SharannOSSuperAdmin));
        Assert.Equal(AppError.Invalid, error.Error);
    }

    [Fact]
    public async Task EndpointPermissionsAndPublicationRespectLiveRoleAndResourceScope()
    {
        var (store, audit, access) = Setup();
        var first = new Organization(Guid.NewGuid(), "First");
        var second = new Organization(Guid.NewGuid(), "Second");
        await store.AddOrganizationAsync(first);
        await store.AddOrganizationAsync(second);
        var property = new Property(Guid.NewGuid(), first.Id, "First Property");
        var other = new Property(Guid.NewGuid(), second.Id, "Other Property");
        await store.AddPropertyAsync(property);
        await store.AddPropertyAsync(other);
        var manager = new StaffUser(Guid.NewGuid(), "manager@example.test", "Manager");
        store.AddProvisionedStaffUser(manager);
        var membership = new StaffMembership(Guid.NewGuid(), manager.Id, first.Id, OfficialRole.HotelManager);
        await store.AddMembershipAsync(membership);
        var assignment = new StaffPropertyAssignment(Guid.NewGuid(), membership.Id, property.Id);
        await store.AddAssignmentAsync(assignment);
        var checker = new StaffPermissionChecker(store);
        var management = new OrganizationManagement(store, access, audit);

        Assert.True(await checker.HasAsync(manager.Id, PermissionCodes.PropertySubmitApproval));
        Assert.False(await checker.HasAsync(manager.Id, PermissionCodes.PlatformPropertyApprove));
        Assert.Equal(AppError.Forbidden, (await Assert.ThrowsAsync<AppException>(() =>
            management.SubmitPropertyForApprovalAsync(manager.Id, other.Id))).Error);
        Assert.Equal(PropertyPublicationStatus.PendingApproval,
            (await management.SubmitPropertyForApprovalAsync(manager.Id, property.Id)).PublicationStatus);
        Assert.Equal(AppError.Forbidden, (await Assert.ThrowsAsync<AppException>(() =>
            management.ApprovePropertyAsync(manager.Id, property.Id))).Error);

        var super = new StaffUser(Guid.NewGuid(), "super@example.test", "Super");
        store.AddProvisionedStaffUser(super);
        store.AddProvisionedPlatformMembership(new StaffMembership(Guid.NewGuid(), super.Id, null,
            OfficialRole.SharannOSSuperAdmin));
        await management.ApprovePropertyAsync(super.Id, property.Id);
        await management.PublishPropertyAsync(super.Id, property.Id);
        Assert.Equal(PropertyPublicationStatus.Published, property.PublicationStatus);
        Assert.Contains(audit.Events, x => x.Action == "platform.access" && x.ActorId == super.Id);
        Assert.Contains(audit.Events, x => x.Action == "property.publish" && x.ActorId == super.Id);

        assignment.Deactivate();
        Assert.Equal(AppError.Forbidden, (await Assert.ThrowsAsync<AppException>(() =>
            management.SubmitPropertyForApprovalAsync(manager.Id, property.Id))).Error);
        membership.Deactivate();
        Assert.False(await checker.HasAsync(manager.Id, PermissionCodes.PropertySubmitApproval));
    }

    [Fact]
    public async Task AccountsFinanceScopeCannotExpandToAnotherPropertyOrOrganization()
    {
        var (store, _, access) = Setup();
        var first = new Organization(Guid.NewGuid(), "First");
        var second = new Organization(Guid.NewGuid(), "Second");
        await store.AddOrganizationAsync(first);
        await store.AddOrganizationAsync(second);
        var assigned = new Property(Guid.NewGuid(), first.Id, "Assigned");
        var unassigned = new Property(Guid.NewGuid(), first.Id, "Unassigned");
        var other = new Property(Guid.NewGuid(), second.Id, "Other");
        await store.AddPropertyAsync(assigned);
        await store.AddPropertyAsync(unassigned);
        await store.AddPropertyAsync(other);
        var accounts = new StaffUser(Guid.NewGuid(), "accounts@example.test", "Accounts");
        store.AddProvisionedStaffUser(accounts);
        var membership = new StaffMembership(Guid.NewGuid(), accounts.Id, first.Id, OfficialRole.Accounts);
        await store.AddMembershipAsync(membership);
        var assignment = new StaffPropertyAssignment(Guid.NewGuid(), membership.Id, assigned.Id);
        await store.AddAssignmentAsync(assignment);
        var checker = new StaffPermissionChecker(store);

        Assert.True(await checker.HasAsync(accounts.Id, PermissionCodes.FinanceReconcile));
        Assert.True(await access.CanPropertyAsync(accounts.Id, assigned.Id, PermissionCodes.FinanceReconcile));
        Assert.False(await access.CanPropertyAsync(accounts.Id, unassigned.Id, PermissionCodes.FinanceReconcile));
        Assert.False(await access.CanPropertyAsync(accounts.Id, other.Id, PermissionCodes.FinanceReconcile));
        Assert.False(await checker.HasAsync(accounts.Id, PermissionCodes.BookingRead));
        Assert.False(await checker.HasAsync(accounts.Id, PermissionCodes.RefundApprove));
        assignment.Deactivate();
        Assert.False(await access.CanPropertyAsync(accounts.Id, assigned.Id, PermissionCodes.FinanceReconcile));
        first.Deactivate();
        Assert.False(await checker.HasAsync(accounts.Id, PermissionCodes.FinanceReconcile));
    }

    private static (InMemoryTenancyStore Store, CapturingAuditSink Audit, StaffScopeAuthorizer Access) Setup()
    {
        var store = new InMemoryTenancyStore();
        var audit = new CapturingAuditSink();
        return (store, audit, new StaffScopeAuthorizer(store, audit));
    }

    private sealed class CapturingAuditSink : IAuditSink
    {
        public List<AuditEvent> Events { get; } = [];
        public Task RecordAsync(AuditEvent auditEvent, CancellationToken ct = default)
        {
            Events.Add(auditEvent);
            return Task.CompletedTask;
        }
    }
}
