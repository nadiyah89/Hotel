import 'dart:async';
import 'dart:math';

abstract final class SampleIds {
  static const org1 = 'a0000001-0000-4000-8000-000000000001';
  static const org2 = 'a0000002-0000-4000-8000-000000000002';
  static const org3 = 'a0000003-0000-4000-8000-000000000003';
  static const property1 = 'b0000001-0000-4000-8000-000000000001';
  static const property2 = 'b0000002-0000-4000-8000-000000000002';
  static const property3 = 'b0000003-0000-4000-8000-000000000003';
  static const property4 = 'b0000004-0000-4000-8000-000000000004';
}

/// The codes mirror the API catalogue. API authorization remains authoritative.
abstract final class StaffPermissions {
  static const organizationManage = 'platform.organization.manage';
  static const propertyApprove = 'platform.property.approve';
  static const propertySubmit = 'property.submitApproval';
  static const organizationRead = 'organization.read';
  static const propertyRead = 'property.read';
  static const bookingRead = 'booking.read';
  static const financeRead = 'platform.finance.read';
  static const refundApprove = 'refund.approve';
  static const subscriptionManage = 'subscription.manage';
  static const staffManage = 'organization.staff.manage';
  static const inventoryRead = 'inventory.read';
  static const pricingRead = 'pricing.read';
}

class StaffSession {
  const StaffSession(this.name, this.role, this.permissions);
  final String name;
  final String role;
  final Set<String> permissions;
  bool can(String permission) => permissions.contains(permission);
}

class OrganizationRecord {
  OrganizationRecord(this.id, this.name, this.status);
  final String id;
  final String name;
  String status;
}

class PropertyRecord {
  PropertyRecord(this.id, this.organizationId, this.name, this.city,
      this.status, this.roomTypes, this.capacity);
  final String id;
  final String organizationId;
  final String name;
  final String city;
  String status;
  final int roomTypes;
  final int capacity;
}

class BookingRecord {
  BookingRecord(this.id, this.propertyId, this.guest, this.roomType,
      this.checkIn, this.checkOut, this.status, this.paymentOption);
  final String id;
  final String propertyId;
  final String guest;
  final String roomType;
  final DateTime checkIn;
  final DateTime checkOut;
  final String status;
  final String paymentOption;
}

class RoomTypeRecord {
  const RoomTypeRecord(this.id, this.propertyId, this.name, this.maxOccupancy, this.active);
  final String id, propertyId, name;
  final int maxOccupancy;
  final bool active;
}

class InventoryRecord {
  const InventoryRecord(this.roomTypeId, this.date, this.physicalCapacity,
      this.manualBlocked, this.maintenanceBlocked, this.reservedQuantity);
  final String roomTypeId;
  final DateTime date;
  final int physicalCapacity, manualBlocked, maintenanceBlocked, reservedQuantity;
  int get available => physicalCapacity - manualBlocked - maintenanceBlocked - reservedQuantity;
}

class NightlyRateRecord {
  const NightlyRateRecord(this.roomTypeId, this.ratePlanName, this.date, this.currency, this.baseAmount);
  final String roomTypeId, ratePlanName, currency;
  final DateTime date;
  final double baseAmount;
}

class BookingHistoryRecord {
  const BookingHistoryRecord(this.bookingId, this.from, this.to, this.at, this.actorKind, this.reason);
  final String bookingId, to, actorKind, reason;
  final String? from;
  final DateTime at;
}

class FinanceRecord {
  FinanceRecord(this.id, this.organizationId, this.propertyId, this.stream,
      this.description, this.status);
  final String id;
  final String organizationId;
  final String? propertyId;
  final String stream;
  final String description;
  String status;
}

class StaffMemberRecord {
  StaffMemberRecord(this.id, this.name, this.role, this.organizationId,
      this.propertyIds, this.active);
  final String id;
  final String name;
  final String role;
  final String? organizationId;
  final List<String> propertyIds;
  bool active;
}

class AuditRecord {
  const AuditRecord(this.time, this.actor, this.action, this.target);
  final DateTime time;
  final String actor;
  final String action;
  final String target;
}

class DashboardSnapshot {
  const DashboardSnapshot(this.organizations, this.properties, this.bookings,
      this.finances, this.staff, this.audit, this.roomTypes, this.inventory,
      this.nightlyRates, this.bookingHistory);
  final List<OrganizationRecord> organizations;
  final List<PropertyRecord> properties;
  final List<BookingRecord> bookings;
  final List<FinanceRecord> finances;
  final List<StaffMemberRecord> staff;
  final List<AuditRecord> audit;
  final List<RoomTypeRecord> roomTypes;
  final List<InventoryRecord> inventory;
  final List<NightlyRateRecord> nightlyRates;
  final List<BookingHistoryRecord> bookingHistory;
}

/// API implementation can replace this boundary without changing screens.
abstract class DashboardRepository {
  Future<StaffSession?> restoreSession();
  Future<StaffSession> signInDemo();
  Future<void> signOut();
  Future<DashboardSnapshot> load();
  Future<void> createOrganization(StaffSession actor, String name);
  Future<void> submitProperty(StaffSession actor, String propertyId);
  Future<void> approveProperty(StaffSession actor, String propertyId);
  Future<void> publishProperty(StaffSession actor, String propertyId);
  Future<void> draftSubscriptionPlan(StaffSession actor, String name);
  Future<void> setStaffActive(StaffSession actor, String staffId, bool active);
  Future<void> assignProperty(StaffSession actor, String staffId, String propertyId);
}

class MockDashboardRepository implements DashboardRepository {
  final Random _random = Random.secure();
  String _newId() {
    final bytes = List<int>.generate(16, (_) => _random.nextInt(256));
    bytes[6] = (bytes[6] & 15) | 64;
    bytes[8] = (bytes[8] & 63) | 128;
    final hex = bytes.map((b) => b.toRadixString(16).padLeft(2, '0')).join();
    return '${hex.substring(0, 8)}-${hex.substring(8, 12)}-${hex.substring(12, 16)}-${hex.substring(16, 20)}-${hex.substring(20)}';
  }
  StaffSession? _session;
  final _organizations = <OrganizationRecord>[
    OrganizationRecord(SampleIds.org1, 'Saffron House Hotels', 'Active'),
    OrganizationRecord(SampleIds.org2, 'Azure Ridge Hospitality', 'Active'),
    OrganizationRecord(SampleIds.org3, 'Mosaic Stays', 'Active'),
  ];
  final _properties = <PropertyRecord>[
    PropertyRecord(SampleIds.property1, SampleIds.org1, 'The Saffron Courtyard', 'Jaipur', 'Published', 4, 38),
    PropertyRecord(SampleIds.property2, SampleIds.org1, 'Saffron River House', 'Udaipur', 'PendingApproval', 3, 24),
    PropertyRecord(SampleIds.property3, SampleIds.org2, 'Azure Peak Retreat', 'Manali', 'Draft', 2, 18),
    PropertyRecord(SampleIds.property4, SampleIds.org3, 'Mosaic Bay', 'Goa', 'Approved', 3, 30),
  ];
  final _bookings = <BookingRecord>[
    BookingRecord('c0000001-0000-4000-8000-000000000001', SampleIds.property1, 'Aarohi Sharma', 'Courtyard King', DateTime(2026, 12, 16), DateTime(2026, 12, 18), 'Confirmed', 'PayAtHotel'),
    BookingRecord('c0000002-0000-4000-8000-000000000002', SampleIds.property1, 'Kabir Mehta', 'Heritage Suite', DateTime(2026, 12, 17), DateTime(2026, 12, 20), 'Held', 'Online'),
    BookingRecord('c0000003-0000-4000-8000-000000000003', SampleIds.property1, 'Ira Nair', 'Courtyard King', DateTime(2026, 12, 10), DateTime(2026, 12, 12), 'CheckedIn', 'PayAtHotel'),
    BookingRecord('c0000004-0000-4000-8000-000000000004', SampleIds.property4, 'Rehan Ali', 'Bay View', DateTime(2026, 12, 22), DateTime(2026, 12, 24), 'PendingOnlinePayment', 'Online'),
    BookingRecord('c0000005-0000-4000-8000-000000000005', SampleIds.property1, 'Mira Shah', 'Garden Room', DateTime(2026, 12, 7), DateTime(2026, 12, 9), 'Cancelled', 'PayAtHotel'),
  ];
  final _finances = <FinanceRecord>[
    FinanceRecord('d0000001-0000-4000-8000-000000000001', SampleIds.org2, null, 'HotelSubscription', 'Unpriced plan draft', 'Draft'),
  ];
  final _roomTypes = <RoomTypeRecord>[
    RoomTypeRecord('f0000001-0000-4000-8000-000000000001', SampleIds.property1, 'Courtyard King', 2, true),
    RoomTypeRecord('f0000002-0000-4000-8000-000000000002', SampleIds.property1, 'Heritage Suite', 4, true),
    RoomTypeRecord('f0000003-0000-4000-8000-000000000003', SampleIds.property2, 'River View', 2, true),
    RoomTypeRecord('f0000004-0000-4000-8000-000000000004', SampleIds.property4, 'Bay View', 2, true),
  ];
  final _inventory = <InventoryRecord>[
    InventoryRecord('f0000001-0000-4000-8000-000000000001', DateTime(2026, 12, 16), 10, 1, 1, 2),
    InventoryRecord('f0000002-0000-4000-8000-000000000002', DateTime(2026, 12, 17), 6, 0, 1, 1),
    InventoryRecord('f0000004-0000-4000-8000-000000000004', DateTime(2026, 12, 22), 8, 1, 0, 1),
  ];
  final _nightlyRates = <NightlyRateRecord>[
    NightlyRateRecord('f0000001-0000-4000-8000-000000000001', 'Flexible sample', DateTime(2026, 12, 16), 'INR', 4800),
    NightlyRateRecord('f0000002-0000-4000-8000-000000000002', 'Flexible sample', DateTime(2026, 12, 17), 'INR', 7200),
    NightlyRateRecord('f0000004-0000-4000-8000-000000000004', 'Flexible sample', DateTime(2026, 12, 22), 'INR', 5600),
  ];
  final _bookingHistory = <BookingHistoryRecord>[
    BookingHistoryRecord('c0000001-0000-4000-8000-000000000001', null, 'Held', DateTime(2026, 12, 8, 10), 'Customer', 'Created'),
    BookingHistoryRecord('c0000001-0000-4000-8000-000000000001', 'Held', 'Confirmed', DateTime(2026, 12, 8, 10, 2), 'Customer', 'Pay at Hotel'),
    BookingHistoryRecord('c0000002-0000-4000-8000-000000000002', null, 'Held', DateTime(2026, 12, 9, 9), 'Customer', 'Created'),
    BookingHistoryRecord('c0000003-0000-4000-8000-000000000003', null, 'Held', DateTime(2026, 12, 7, 8), 'Customer', 'Created'),
    BookingHistoryRecord('c0000003-0000-4000-8000-000000000003', 'Held', 'Confirmed', DateTime(2026, 12, 7, 8, 2), 'Customer', 'Pay at Hotel'),
    BookingHistoryRecord('c0000003-0000-4000-8000-000000000003', 'Confirmed', 'CheckedIn', DateTime(2026, 12, 10, 14), 'Staff', 'Arrival'),
    BookingHistoryRecord('c0000004-0000-4000-8000-000000000004', null, 'Held', DateTime(2026, 12, 9, 11), 'Customer', 'Created'),
    BookingHistoryRecord('c0000004-0000-4000-8000-000000000004', 'Held', 'PendingOnlinePayment', DateTime(2026, 12, 9, 11, 2), 'Customer', 'Online payment selected'),
    BookingHistoryRecord('c0000005-0000-4000-8000-000000000005', null, 'Held', DateTime(2026, 12, 6, 10), 'Customer', 'Created'),
    BookingHistoryRecord('c0000005-0000-4000-8000-000000000005', 'Held', 'Confirmed', DateTime(2026, 12, 6, 10, 2), 'Customer', 'Pay at Hotel'),
    BookingHistoryRecord('c0000005-0000-4000-8000-000000000005', 'Confirmed', 'Cancelled', DateTime(2026, 12, 7, 9), 'Customer', 'Cancelled'),
  ];
  final _staff = <StaffMemberRecord>[
    StaffMemberRecord('e0000001-0000-4000-8000-000000000001', 'Platform Operator', 'SharannOSSuperAdmin', null, [], true),
    StaffMemberRecord('e0000002-0000-4000-8000-000000000002', 'Nisha Rao', 'OrganizationAdmin', SampleIds.org1, [], true),
    StaffMemberRecord('e0000003-0000-4000-8000-000000000003', 'Arjun Sen', 'HotelManager', SampleIds.org1, [SampleIds.property1], true),
    StaffMemberRecord('e0000004-0000-4000-8000-000000000004', 'Tara Bose', 'FrontDesk', SampleIds.org1, [SampleIds.property1], true),
    StaffMemberRecord('e0000005-0000-4000-8000-000000000005', 'Dev Khanna', 'Accounts', SampleIds.org2, [SampleIds.property3], false),
  ];
  final _audit = <AuditRecord>[
    AuditRecord(DateTime(2026, 12, 10, 9, 15), 'Platform Operator', 'Property submitted', 'Saffron River House'),
    AuditRecord(DateTime(2026, 12, 10, 8, 40), 'Platform Operator', 'Plan draft created', 'Unpriced plan draft'),
  ];

  static const demoSession = StaffSession('Platform Operator', 'SharannOSSuperAdmin', {
    StaffPermissions.organizationManage, StaffPermissions.organizationRead,
    StaffPermissions.propertyApprove, StaffPermissions.propertyRead,
    StaffPermissions.propertySubmit, StaffPermissions.inventoryRead,
    StaffPermissions.pricingRead,
    StaffPermissions.bookingRead, StaffPermissions.financeRead,
    StaffPermissions.refundApprove, StaffPermissions.subscriptionManage,
    StaffPermissions.staffManage,
  });

  @override
  Future<StaffSession?> restoreSession() async => _session;
  @override
  Future<StaffSession> signInDemo() async => _session = demoSession;
  @override
  Future<void> signOut() async => _session = null;
  @override
  Future<DashboardSnapshot> load() async => DashboardSnapshot(
      List.of(_organizations), List.of(_properties), List.of(_bookings),
      List.of(_finances), List.of(_staff), List.of(_audit), List.of(_roomTypes),
      List.of(_inventory), List.of(_nightlyRates), List.of(_bookingHistory));

  void _require(StaffSession actor, String permission) {
    if (!actor.can(permission)) throw StateError('Permission required: $permission');
  }
  void _log(String action, String target) => _audit.insert(0,
      AuditRecord(DateTime.now(), 'Platform Operator', action, target));

  @override
  Future<void> createOrganization(StaffSession actor, String name) async {
    _require(actor, StaffPermissions.organizationManage);
    if (name.trim().isEmpty) throw ArgumentError('Organization name is required.');
    _organizations.add(OrganizationRecord(_newId(), name.trim(), 'Active'));
    _log('Organization created · simulated', name.trim());
  }
  PropertyRecord _property(String id) => _properties.firstWhere((p) => p.id == id);
  @override
  Future<void> submitProperty(StaffSession actor, String propertyId) async {
    _require(actor, StaffPermissions.propertySubmit);
    final p = _property(propertyId);
    if (p.status != 'Draft') throw StateError('Only draft properties can be submitted.');
    p.status = 'PendingApproval'; _log('Property submitted · simulated', p.name);
  }
  @override
  Future<void> approveProperty(StaffSession actor, String propertyId) async {
    _require(actor, StaffPermissions.propertyApprove);
    final p = _property(propertyId);
    if (p.status != 'PendingApproval') throw StateError('Only submitted properties can be approved.');
    p.status = 'Approved'; _log('Property approved · simulated', p.name);
  }
  @override
  Future<void> publishProperty(StaffSession actor, String propertyId) async {
    _require(actor, StaffPermissions.propertyApprove);
    final p = _property(propertyId);
    if (p.status != 'Approved') throw StateError('Only approved properties can be published.');
    p.status = 'Published'; _log('Property published · simulated', p.name);
  }
  @override
  Future<void> draftSubscriptionPlan(StaffSession actor, String name) async {
    _require(actor, StaffPermissions.subscriptionManage);
    if (name.trim().isEmpty) throw ArgumentError('Plan name is required.');
    _finances.add(FinanceRecord(_newId(),
      SampleIds.org1, null, 'HotelSubscription', name.trim(), 'Draft'));
    _log('Plan draft created · simulated', name.trim());
  }
  @override
  Future<void> setStaffActive(StaffSession actor, String staffId, bool active) async {
    _require(actor, StaffPermissions.staffManage);
    final person = _staff.firstWhere((x) => x.id == staffId);
    if (person.role == 'SharannOSSuperAdmin') throw StateError('Super Admin changes require the operator console.');
    if (active) throw StateError('Membership activation is not available in the API.');
    person.active = false; _log('Membership deactivated · simulated', person.name);
  }
  @override
  Future<void> assignProperty(StaffSession actor, String staffId, String propertyId) async {
    _require(actor, StaffPermissions.staffManage);
    final person = _staff.firstWhere((x) => x.id == staffId);
    final property = _property(propertyId);
    if (person.organizationId != property.organizationId || person.role == 'OrganizationAdmin' ||
        person.role == 'SharannOSSuperAdmin') { throw StateError('Assignment must remain within the staff organization.'); }
    if (!person.propertyIds.contains(propertyId)) person.propertyIds.add(propertyId);
    _log('Property assignment · simulated', '${person.name} → ${property.name}');
  }
}
