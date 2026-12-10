using System.Security.Claims;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Api;

public sealed record CreateOrganizationRequest(string Name);
public sealed record OrganizationResponse(Guid Id, string Name, bool IsActive);
public sealed record CreatePropertyRequest(string Name);
public sealed record PropertyResponse(Guid Id, Guid OrganizationId, string Name, bool IsActive,
    PropertyPublicationStatus PublicationStatus);
public sealed record CreateMembershipRequest(Guid StaffUserId, OfficialRole Role);
public sealed record MembershipResponse(Guid Id, Guid StaffUserId, Guid? OrganizationId, OfficialRole Role, bool IsActive);
public sealed record AssignPropertyRequest(Guid PropertyId);
public sealed record AssignmentResponse(Guid Id, Guid MembershipId, Guid PropertyId, bool IsActive);

public static class TenancyEndpoints
{
    public static void MapTenancyEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization("StaffOnly");

        var organizations = api.MapGroup("/organizations").WithTags("Organizations");
        organizations.MapPost("/", async (CreateOrganizationRequest request, HttpContext http,
            OrganizationManagement service, CancellationToken ct) =>
        {
            var organization = await service.CreateAsync(ActorId(http), request.Name, ct);
            return Results.Created($"/api/v1/organizations/{organization.Id}", ToResponse(organization));
        }).WithName("CreateOrganization").Produces<OrganizationResponse>(StatusCodes.Status201Created)
          .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);

        organizations.MapGet("/{organizationId:guid}", async (Guid organizationId, HttpContext http,
            OrganizationManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.GetAsync(ActorId(http), organizationId, ct))))
            .WithName("GetOrganization").Produces<OrganizationResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);

        organizations.MapPost("/{organizationId:guid}/properties", async (Guid organizationId,
            CreatePropertyRequest request, HttpContext http, OrganizationManagement service, CancellationToken ct) =>
        {
            var property = await service.CreatePropertyAsync(ActorId(http), organizationId, request.Name, ct);
            return Results.Created($"/api/v1/properties/{property.Id}", ToResponse(property));
        }).WithTags("Properties").WithName("CreateProperty")
          .Produces<PropertyResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status401Unauthorized)
          .ProducesProblem(StatusCodes.Status403Forbidden);

        api.MapGet("/properties/{propertyId:guid}", async (Guid propertyId, HttpContext http,
            OrganizationManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.GetPropertyAsync(ActorId(http), propertyId, ct))))
            .WithTags("Properties").WithName("GetProperty").Produces<PropertyResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);

        api.MapPost("/properties/{propertyId:guid}/submit-approval", async (Guid propertyId, HttpContext http,
            OrganizationManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.SubmitPropertyForApprovalAsync(ActorId(http), propertyId, ct))))
            .WithTags("Properties").WithName("SubmitPropertyForApproval").Produces<PropertyResponse>()
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict);
        api.MapPost("/properties/{propertyId:guid}/approve", async (Guid propertyId, HttpContext http,
            OrganizationManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.ApprovePropertyAsync(ActorId(http), propertyId, ct))))
            .WithTags("Properties").WithName("ApproveProperty").Produces<PropertyResponse>()
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict);
        api.MapPost("/properties/{propertyId:guid}/publish", async (Guid propertyId, HttpContext http,
            OrganizationManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.PublishPropertyAsync(ActorId(http), propertyId, ct))))
            .WithTags("Properties").WithName("PublishProperty").Produces<PropertyResponse>()
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict);

        organizations.MapPost("/{organizationId:guid}/staff-memberships", async (Guid organizationId,
            CreateMembershipRequest request, HttpContext http, StaffMembershipManagement service, CancellationToken ct) =>
        {
            var membership = await service.AddAsync(ActorId(http), request.StaffUserId, organizationId, request.Role, ct);
            return Results.Created($"/api/v1/staff-memberships/{membership.Id}", ToResponse(membership));
        }).WithTags("Staff memberships").WithName("CreateStaffMembership")
          .Produces<MembershipResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status401Unauthorized)
          .ProducesProblem(StatusCodes.Status403Forbidden);

        var memberships = api.MapGroup("/staff-memberships").WithTags("Staff memberships");
        memberships.MapGet("/{membershipId:guid}", async (Guid membershipId, HttpContext http,
            StaffMembershipManagement service, CancellationToken ct) =>
            Results.Ok(ToResponse(await service.GetAsync(ActorId(http), membershipId, ct))))
            .WithName("GetStaffMembership").Produces<MembershipResponse>();
        memberships.MapPost("/{membershipId:guid}/deactivate", async (Guid membershipId, HttpContext http,
            StaffMembershipManagement service, CancellationToken ct) =>
        {
            await service.DeactivateAsync(ActorId(http), membershipId, ct);
            return Results.NoContent();
        }).WithName("DeactivateStaffMembership").Produces(StatusCodes.Status204NoContent);
        memberships.MapPost("/{membershipId:guid}/property-assignments", async (Guid membershipId,
            AssignPropertyRequest request, HttpContext http, StaffMembershipManagement service, CancellationToken ct) =>
        {
            var assignment = await service.AssignPropertyAsync(ActorId(http), membershipId, request.PropertyId, ct);
            return Results.Created($"/api/v1/property-assignments/{assignment.Id}", ToResponse(assignment));
        }).WithName("AssignStaffProperty").Produces<AssignmentResponse>(StatusCodes.Status201Created);

        api.MapPost("/property-assignments/{assignmentId:guid}/deactivate", async (Guid assignmentId,
            HttpContext http, StaffMembershipManagement service, CancellationToken ct) =>
        {
            await service.DeactivateAssignmentAsync(ActorId(http), assignmentId, ct);
            return Results.NoContent();
        }).WithTags("Staff memberships").WithName("DeactivateStaffPropertyAssignment")
          .Produces(StatusCodes.Status204NoContent);
    }

    private static Guid ActorId(HttpContext http) =>
        Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id : throw new AppException(AppError.Forbidden, "An authenticated staff user is required.");

    private static OrganizationResponse ToResponse(Organization value) => new(value.Id, value.Name, value.IsActive);
    private static PropertyResponse ToResponse(Property value) =>
        new(value.Id, value.OrganizationId, value.Name, value.IsActive, value.PublicationStatus);
    private static MembershipResponse ToResponse(StaffMembership value) =>
        new(value.Id, value.StaffUserId, value.OrganizationId, value.Role, value.IsActive);
    private static AssignmentResponse ToResponse(StaffPropertyAssignment value) =>
        new(value.Id, value.MembershipId, value.PropertyId, value.IsActive);
}
