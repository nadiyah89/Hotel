using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using SharannOS.Application;
using SharannOS.Domain;

namespace SharannOS.Api;

public static class EndpointPermissions
{
    public static IReadOnlyDictionary<string, string> Staff { get; } = BuildStaff();
    public static IReadOnlyDictionary<string, string> Customer { get; } = BuildCustomer();
    public static IReadOnlySet<string> StaffIdentityActions { get; } = new HashSet<string>(
        ["RotateSuperAdminRecoveryCodes", "StaffLogoutAll", "GetStaffProfile"], StringComparer.Ordinal);

    public static async Task EnforceAsync(HttpContext http, RequestDelegate next)
    {
        var endpoint = http.GetEndpoint();
        if (endpoint is null) { await next(http); return; }
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
        var name = endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;
        if (policies.Any(x => x.Policy == "StaffOnly"))
        {
            if (name is null) throw new AppException(AppError.Forbidden, "Unnamed staff endpoint denied.");
            if (Staff.TryGetValue(name, out var permission))
            {
                if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var staffId) ||
                    !await http.RequestServices.GetRequiredService<StaffPermissionChecker>()
                        .HasAsync(staffId, permission, http.RequestAborted))
                    throw new AppException(AppError.Forbidden, "Staff permission denied.");
            }
            else if (!StaffIdentityActions.Contains(name))
                throw new AppException(AppError.Forbidden, "Unmapped staff endpoint denied.");
        }
        if (policies.Any(x => x.Policy == "CustomerOnly"))
        {
            if (name is null || !Customer.TryGetValue(name, out var permission) ||
                !RolePermissions.Has(OfficialRole.Customer, permission) ||
                string.IsNullOrWhiteSpace(http.User.FindFirstValue("firebase_uid")))
                throw new AppException(AppError.Forbidden, "Customer permission denied.");
        }
        await next(http);
    }

    public static void ValidateCoverage(WebApplication app)
    {
        foreach (var endpoint in ((IEndpointRouteBuilder)app).DataSources.SelectMany(x => x.Endpoints))
        {
            var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            var name = endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;
            if (policies.Any(x => x.Policy == "StaffOnly") &&
                (name is null || (!Staff.ContainsKey(name) && !StaffIdentityActions.Contains(name))))
                throw new InvalidOperationException($"Staff endpoint lacks a permission mapping: {endpoint.DisplayName}");
            if (policies.Any(x => x.Policy == "CustomerOnly") &&
                (name is null || !Customer.ContainsKey(name)))
                throw new InvalidOperationException($"Customer endpoint lacks a permission mapping: {endpoint.DisplayName}");
        }
    }

    private static IReadOnlyDictionary<string, string> BuildStaff()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string permission, params string[] names)
        {
            foreach (var name in names)
                if (!map.TryAdd(name, permission)) throw new InvalidOperationException($"Duplicate endpoint permission: {name}");
        }
        Add(PermissionCodes.PlatformOrganizationManage, "CreateOrganization");
        Add(PermissionCodes.OrganizationRead, "GetOrganization");
        Add(PermissionCodes.OrganizationManage, "CreateProperty");
        Add(PermissionCodes.PropertyRead, "GetProperty", "GetPropertyDetails", "GetPropertyFacilities",
            "GetPropertyMediaMetadata", "GetPropertyPolicies");
        Add(PermissionCodes.PropertyConfigure, "SavePropertyDetails", "AddPropertyFacility",
            "AddPropertyMediaMetadata", "AddPropertyPolicy");
        Add(PermissionCodes.PropertySubmitApproval, "SubmitPropertyForApproval");
        Add(PermissionCodes.PlatformPropertyApprove, "ApproveProperty", "PublishProperty");
        Add(PermissionCodes.OrganizationStaffManage, "CreateStaffMembership", "GetStaffMembership",
            "DeactivateStaffMembership", "AssignStaffProperty", "DeactivateStaffPropertyAssignment");
        Add(PermissionCodes.InventoryManage, "AddRoomType", "AddPhysicalRoom", "ConfigureInventoryDay",
            "SetPhysicalRoomStatus", "AddRoomMaintenanceBlock");
        Add(PermissionCodes.InventoryRead, "GetRoomType", "GetPhysicalRooms", "GetStaffAvailability");
        Add(PermissionCodes.PricingManage, "AddRatePlan", "SaveNightlyPrice");
        Add(PermissionCodes.PricingRead, "GetNightlyPrice");
        Add(PermissionCodes.BookingCreateStaff, "CreateStaffAssistedBooking");
        Add(PermissionCodes.BookingRead, "ListPropertyBookings", "GetStaffBooking", "GetStaffBookingHistory",
            "GetBookingRoomAssignments", "GetBookingStay");
        Add(PermissionCodes.BookingModify, "StartStaffOnlinePayment", "ConfirmStaffPayAtHotelBooking");
        Add(PermissionCodes.BookingCancelStaff, "CancelStaffBooking");
        Add(PermissionCodes.StayAssignRoom, "AssignPhysicalRoom");
        Add(PermissionCodes.StayCheckIn, "CheckInBooking");
        Add(PermissionCodes.StayCheckOut, "CheckOutBooking", "CompleteBookingStay");
        Add(PermissionCodes.CustomerPaymentRead, "GetStaffCustomerPayment",
            "GetStaffProviderPaymentEvents", "GetStaffRefundRequests");
        Add(PermissionCodes.RefundRequest, "RequestCustomerRefund");
        Add(PermissionCodes.RefundApprove, "DecideCustomerRefund");
        Add(PermissionCodes.SubscriptionManage, "DraftSubscriptionPlan");
        Add(PermissionCodes.SubscriptionRead, "ListSubscriptionPlans", "GetOrganizationSubscriptionRecords");
        Add(PermissionCodes.BookingFeeRead, "GetPropertyBookingFees", "GetOrganizationBookingFeeRecords");
        Add(PermissionCodes.FinanceReconcile, "GetOrganizationFinanceLedger", "GetPropertyFinanceLedger",
            "GetOrganizationReconciliations", "GetReconciliationExceptions", "GetOrganizationFinanceAudit");
        Add(PermissionCodes.PlatformFinanceRead, "GetPlatformFinanceAudit");
        if (map.Values.Any(x => !RolePermissions.Has(OfficialRole.SharannOSSuperAdmin, x)))
            throw new InvalidOperationException("An endpoint permission is missing from the Super Admin catalogue.");
        return map;
    }
    private static IReadOnlyDictionary<string, string> BuildCustomer()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string permission, params string[] names)
        {
            if (!RolePermissions.Has(OfficialRole.Customer, permission))
                throw new InvalidOperationException($"Unknown customer permission: {permission}");
            foreach (var name in names)
                if (!map.TryAdd(name, permission)) throw new InvalidOperationException($"Duplicate customer endpoint: {name}");
        }
        Add(PermissionCodes.CustomerProfileReadOwn, "GetMyCustomerProfile", "RestoreCustomerSession");
        Add(PermissionCodes.CustomerProfileManageOwn, "UpdateMyCustomerProfile");
        Add(PermissionCodes.BookingCreateOwn, "CreateMyBooking", "ConfirmMyPayAtHotelBooking");
        Add(PermissionCodes.BookingReadOwn, "ListMyBookings", "GetMyBooking", "GetMyBookingHistory");
        Add(PermissionCodes.CustomerPaymentInitiateOwn, "StartMyOnlinePayment");
        Add(PermissionCodes.BookingCancelOwn, "CancelMyBooking");
        Add(PermissionCodes.CustomerPaymentReadOwn, "GetOwnCustomerPayment", "GetOwnPaymentAttempts",
            "GetOwnRefundRequests");
        return map;
    }
}
