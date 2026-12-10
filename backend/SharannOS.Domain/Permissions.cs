namespace SharannOS.Domain;

public enum OfficialRole
{
    SharannOSSuperAdmin,
    OrganizationAdmin,
    HotelManager,
    FrontDesk,
    Accounts,
    Customer
}

public static class PermissionCodes
{
    public const string PlatformOrganizationManage = "platform.organization.manage";
    public const string PlatformPropertyApprove = "platform.property.approve";
    public const string PlatformStaffProvision = "platform.staff.provision";
    public const string PlatformFinanceRead = "platform.finance.read";
    public const string PlatformFinanceReconcile = "platform.finance.reconcile";
    public const string OrganizationRead = "organization.read";
    public const string OrganizationManage = "organization.manage";
    public const string OrganizationStaffManage = "organization.staff.manage";
    public const string SubscriptionRead = "subscription.read";
    public const string SubscriptionManage = "subscription.manage";
    public const string PropertyRead = "property.read";
    public const string PropertyConfigure = "property.configure";
    public const string PropertySubmitApproval = "property.submitApproval";
    public const string InventoryRead = "inventory.read";
    public const string InventoryManage = "inventory.manage";
    public const string PricingRead = "pricing.read";
    public const string PricingManage = "pricing.manage";
    public const string BookingRead = "booking.read";
    public const string BookingCreateStaff = "booking.createStaff";
    public const string BookingModify = "booking.modify";
    public const string BookingCancelStaff = "booking.cancelStaff";
    public const string StayAssignRoom = "stay.assignRoom";
    public const string StayCheckIn = "stay.checkIn";
    public const string StayCheckOut = "stay.checkOut";
    public const string CustomerPaymentRead = "customerPayment.read";
    public const string BookingFeeRead = "bookingFee.read";
    public const string RefundRequest = "refund.request";
    public const string RefundApprove = "refund.approve";
    public const string RefundSubmit = "refund.submit";
    public const string FinanceReconcile = "finance.reconcile";
    public const string BookingCreateOwn = "booking.createOwn";
    public const string BookingReadOwn = "booking.readOwn";
    public const string BookingCancelOwn = "booking.cancelOwn";
    public const string CustomerPaymentInitiateOwn = "customerPayment.initiateOwn";
    public const string CustomerPaymentReadOwn = "customerPayment.readOwn";
    public const string CustomerProfileReadOwn = "customerProfile.readOwn";
    public const string CustomerProfileManageOwn = "customerProfile.manageOwn";

    // Discovery and availability are anonymous endpoint policies, not role grants.
}

public static class RolePermissions
{
    private static readonly IReadOnlyDictionary<OfficialRole, IReadOnlySet<string>> Mapping =
        new Dictionary<OfficialRole, IReadOnlySet<string>>
        {
            [OfficialRole.SharannOSSuperAdmin] = Set(
                PermissionCodes.PlatformOrganizationManage, PermissionCodes.PlatformPropertyApprove,
                PermissionCodes.PlatformStaffProvision, PermissionCodes.PlatformFinanceRead,
                PermissionCodes.PlatformFinanceReconcile, PermissionCodes.OrganizationRead,
                PermissionCodes.OrganizationManage, PermissionCodes.OrganizationStaffManage,
                PermissionCodes.SubscriptionRead, PermissionCodes.SubscriptionManage,
                PermissionCodes.PropertyRead, PermissionCodes.PropertyConfigure,
                PermissionCodes.PropertySubmitApproval, PermissionCodes.InventoryRead,
                PermissionCodes.InventoryManage, PermissionCodes.PricingRead, PermissionCodes.PricingManage,
                PermissionCodes.BookingRead, PermissionCodes.BookingCreateStaff, PermissionCodes.BookingModify,
                PermissionCodes.BookingCancelStaff, PermissionCodes.StayAssignRoom, PermissionCodes.StayCheckIn,
                PermissionCodes.StayCheckOut, PermissionCodes.CustomerPaymentRead, PermissionCodes.BookingFeeRead,
                PermissionCodes.RefundRequest, PermissionCodes.RefundApprove, PermissionCodes.RefundSubmit,
                PermissionCodes.FinanceReconcile),
            [OfficialRole.OrganizationAdmin] = Set(
                PermissionCodes.OrganizationRead, PermissionCodes.OrganizationManage,
                PermissionCodes.OrganizationStaffManage, PermissionCodes.SubscriptionRead,
                PermissionCodes.PropertyRead, PermissionCodes.PropertyConfigure,
                PermissionCodes.PropertySubmitApproval, PermissionCodes.InventoryRead,
                PermissionCodes.InventoryManage, PermissionCodes.PricingRead, PermissionCodes.PricingManage,
                PermissionCodes.BookingRead, PermissionCodes.BookingCreateStaff, PermissionCodes.BookingModify,
                PermissionCodes.BookingCancelStaff, PermissionCodes.StayAssignRoom, PermissionCodes.StayCheckIn,
                PermissionCodes.StayCheckOut, PermissionCodes.CustomerPaymentRead, PermissionCodes.BookingFeeRead,
                PermissionCodes.RefundRequest, PermissionCodes.FinanceReconcile),
            [OfficialRole.HotelManager] = Set(
                PermissionCodes.PropertyRead, PermissionCodes.PropertyConfigure,
                PermissionCodes.PropertySubmitApproval, PermissionCodes.InventoryRead,
                PermissionCodes.InventoryManage, PermissionCodes.PricingRead, PermissionCodes.PricingManage,
                PermissionCodes.BookingRead, PermissionCodes.BookingCreateStaff, PermissionCodes.BookingModify,
                PermissionCodes.BookingCancelStaff, PermissionCodes.StayAssignRoom, PermissionCodes.StayCheckIn,
                PermissionCodes.StayCheckOut, PermissionCodes.CustomerPaymentRead, PermissionCodes.BookingFeeRead,
                PermissionCodes.RefundRequest),
            [OfficialRole.FrontDesk] = Set(
                PermissionCodes.PropertyRead, PermissionCodes.InventoryRead, PermissionCodes.PricingRead,
                PermissionCodes.BookingRead, PermissionCodes.BookingCreateStaff, PermissionCodes.BookingModify,
                PermissionCodes.StayAssignRoom, PermissionCodes.StayCheckIn, PermissionCodes.StayCheckOut),
            [OfficialRole.Accounts] = Set(
                PermissionCodes.SubscriptionRead, PermissionCodes.PropertyRead,
                PermissionCodes.CustomerPaymentRead, PermissionCodes.BookingFeeRead,
                PermissionCodes.RefundRequest, PermissionCodes.FinanceReconcile),
            [OfficialRole.Customer] = Set(
                PermissionCodes.BookingCreateOwn, PermissionCodes.BookingReadOwn,
                PermissionCodes.BookingCancelOwn, PermissionCodes.CustomerPaymentInitiateOwn,
                PermissionCodes.CustomerPaymentReadOwn, PermissionCodes.CustomerProfileReadOwn,
                PermissionCodes.CustomerProfileManageOwn)
        };

    public static IReadOnlySet<string> For(OfficialRole role) => Mapping[role];
    public static bool Has(OfficialRole role, string permission) => Mapping.TryGetValue(role, out var set) && set.Contains(permission);
    private static IReadOnlySet<string> Set(params string[] codes) => new HashSet<string>(codes, StringComparer.Ordinal);
}
