import 'customer_models.dart';
import 'customer_repositories.dart';

abstract final class SampleCustomerIds {
  static const customer = 'c1000001-0000-4000-8000-000000000001';
  static const org = 'a0000001-0000-4000-8000-000000000001';
  static const courtyard = 'b0000001-0000-4000-8000-000000000001';
  static const river = 'b0000002-0000-4000-8000-000000000002';
  static const king = 'f0000001-0000-4000-8000-000000000001';
  static const suite = 'f0000002-0000-4000-8000-000000000002';
  static const riverType = 'f0000003-0000-4000-8000-000000000003';
  static const kingPlan = 'f1000001-0000-4000-8000-000000000001';
  static const suitePlan = 'f1000002-0000-4000-8000-000000000002';
  static const riverPlan = 'f1000003-0000-4000-8000-000000000003';
}

class MockCustomerAuthRepository implements CustomerAuthRepository {
  CustomerIdentity? _identity;
  @override
  bool get simulated => true;
  @override
  Future<CustomerIdentity?> restore() async => _identity;
  @override
  Future<void> requestCode(
    String phone, {
    required void Function() onSent,
    required void Function(String) onError,
    required void Function() onAutoVerified,
  }) async => throw StateError(
    'OTP verification requires a configured Firebase test project.',
  );
  @override
  Future<CustomerIdentity> verifyCode(String otp) async =>
      throw StateError('A simulated preview cannot verify Firebase OTPs.');
  @override
  Future<CustomerIdentity> enterSample() async =>
      _identity = const CustomerIdentity(
        SampleCustomerIds.customer,
        '',
        'Sample Guest',
        'Active',
        simulated: true,
      );
  @override
  Future<String?> freshIdToken() async => null;
  @override
  Future<void> logout() async {
    _identity = null;
  }

  void setIdentity(CustomerIdentity value) => _identity = value;
}

class MockCustomerDiscoveryRepository implements CustomerDiscoveryRepository {
  MockCustomerDiscoveryRepository() {
    final today = customerDay(DateTime.now().toUtc());
    for (var offset = 1; offset <= 14; offset++) {
      final day = today.add(Duration(days: offset));
      _nights.add(
        CustomerAvailabilityNight(
          day,
          3,
          offset < 5 ? 1 : 0,
          offset < 5 ? 2 : 3,
        ),
      );
    }
  }
  final _nights = <CustomerAvailabilityNight>[];
  late final _properties = <CustomerProperty>[
    CustomerProperty(
      SampleCustomerIds.courtyard,
      SampleCustomerIds.org,
      'The Saffron Courtyard',
      'Sample heritage stay; listing is not from the live API.',
      'Sample address, Jaipur',
      'Jaipur',
      'IN',
      'Asia/Kolkata',
      'Published',
      const [
        CustomerFacility('wifi', 'Wi-Fi'),
        CustomerFacility('parking', 'Parking'),
      ],
      const [],
      [
        CustomerPolicy(
          'd0000001-0000-4000-8000-000000000001',
          'Cancellation',
          'Sample policy text; not a commercial commitment',
          customerDay(DateTime.now().toUtc()).subtract(const Duration(days: 1)),
        ),
      ],
      const [
        CustomerRoomType(
          SampleCustomerIds.king,
          SampleCustomerIds.courtyard,
          'Courtyard King',
          2,
          SampleCustomerIds.kingPlan,
          'INR',
        ),
        CustomerRoomType(
          SampleCustomerIds.suite,
          SampleCustomerIds.courtyard,
          'Heritage Suite',
          4,
          SampleCustomerIds.suitePlan,
          'INR',
        ),
      ],
    ),
    CustomerProperty(
      SampleCustomerIds.river,
      SampleCustomerIds.org,
      'Saffron River House',
      'Sample riverside stay; listing is not from the live API.',
      'Sample address, Udaipur',
      'Udaipur',
      'IN',
      'Asia/Kolkata',
      'Published',
      const [CustomerFacility('wifi', 'Wi-Fi')],
      const [],
      [
        CustomerPolicy(
          'd0000002-0000-4000-8000-000000000002',
          'Cancellation',
          'Sample policy text; not a commercial commitment',
          customerDay(DateTime.now().toUtc()).subtract(const Duration(days: 1)),
        ),
      ],
      const [
        CustomerRoomType(
          SampleCustomerIds.riverType,
          SampleCustomerIds.river,
          'River View',
          2,
          SampleCustomerIds.riverPlan,
          'INR',
        ),
      ],
    ),
  ];
  @override
  Future<List<CustomerProperty>> discover({String query = ''}) async =>
      _properties
          .where(
            (p) =>
                p.publication == 'Published' &&
                '${p.name} ${p.city}'.toLowerCase().contains(
                  query.toLowerCase(),
                ),
          )
          .toList();
  @override
  Future<CustomerProperty> property(String id) async =>
      _properties.firstWhere((p) => p.id == id && p.publication == 'Published');
  @override
  Future<CustomerAvailability> availability(
    String roomTypeId,
    DateTime checkIn,
    DateTime checkOut,
  ) async {
    checkIn = customerDay(checkIn);
    checkOut = customerDay(checkOut);
    if (!checkOut.isAfter(checkIn) ||
        !_properties.any((p) => p.roomTypes.any((t) => t.id == roomTypeId))) {
      throw ArgumentError('Valid stay and published room type required.');
    }
    final rows = <CustomerAvailabilityNight>[];
    for (
      var day = checkIn;
      day.isBefore(checkOut);
      day = day.add(const Duration(days: 1))
    ) {
      rows.add(
        _nights.where((x) => x.date == day).firstOrNull ??
            CustomerAvailabilityNight(day, 0, 0, 0),
      );
    }
    var available = rows.first.available;
    for (final row in rows) {
      if (row.available < available) available = row.available;
    }
    return CustomerAvailability(roomTypeId, checkIn, checkOut, available, rows);
  }

  @override
  Future<CustomerNightRate?> nightlyBaseRate(
    String ratePlanId,
    DateTime date,
  ) async {
    if (![
      SampleCustomerIds.kingPlan,
      SampleCustomerIds.suitePlan,
      SampleCustomerIds.riverPlan,
    ].contains(ratePlanId)) {
      return null;
    }
    final amount = switch (ratePlanId) {
      SampleCustomerIds.kingPlan => 4800.0,
      SampleCustomerIds.suitePlan => 7200.0,
      _ => 5600.0,
    };
    return CustomerNightRate(customerDay(date), amount);
  }
}

class MockCustomerBookingRepository implements CustomerBookingRepository {
  MockCustomerBookingRepository(this.auth) {
    final start = customerDay(
      DateTime.now().toUtc(),
    ).add(const Duration(days: 3));
    CustomerPriceSnapshot price(double amount) => CustomerPriceSnapshot(
      'INR',
      1,
      [
        CustomerNightRate(start, amount),
        CustomerNightRate(start.add(const Duration(days: 1)), amount),
      ],
      const [],
      const [],
      amount * 2,
      0,
      0,
      amount * 2,
    );
    final policy = CustomerPolicySnapshot([
      CustomerPolicy(
        'd0000001-0000-4000-8000-000000000001',
        'Cancellation',
        'Sample policy text; not a commercial commitment',
        start.subtract(const Duration(days: 5)),
      ),
    ]);
    _bookings.addAll([
      CustomerBooking(
        'e0000001-0000-4000-8000-000000000001',
        SampleCustomerIds.customer,
        SampleCustomerIds.org,
        SampleCustomerIds.courtyard,
        SampleCustomerIds.king,
        SampleCustomerIds.kingPlan,
        start,
        start.add(const Duration(days: 2)),
        1,
        'PayAtHotel',
        'Confirmed',
        price(4800),
        policy,
        const [CustomerBookingGuest('Sample Guest', true)],
        [
          CustomerBookingHistory(
            null,
            'Held',
            start.subtract(const Duration(days: 2)),
            'Customer',
            'Inventory held',
          ),
          CustomerBookingHistory(
            'Held',
            'Confirmed',
            start.subtract(const Duration(days: 2)),
            'Customer',
            'Pay at Hotel confirmation',
          ),
        ],
      ),
      CustomerBooking(
        'e0000002-0000-4000-8000-000000000002',
        SampleCustomerIds.customer,
        SampleCustomerIds.org,
        SampleCustomerIds.courtyard,
        SampleCustomerIds.suite,
        SampleCustomerIds.suitePlan,
        start,
        start.add(const Duration(days: 2)),
        1,
        'Online',
        'PendingOnlinePayment',
        price(7200),
        policy,
        const [CustomerBookingGuest('Sample Guest', true)],
        [
          CustomerBookingHistory(
            null,
            'Held',
            start.subtract(const Duration(days: 1)),
            'Customer',
            'Inventory held',
          ),
          CustomerBookingHistory(
            'Held',
            'PendingOnlinePayment',
            start.subtract(const Duration(days: 1)),
            'Customer',
            'Awaiting verified online payment',
          ),
        ],
      ),
    ]);
  }
  final MockCustomerAuthRepository auth;
  final _bookings = <CustomerBooking>[];
  String get _customerId {
    final id = auth._identity;
    if (id == null) throw StateError('Sample account required.');
    return id.id;
  }

  CustomerBooking _own(String id) {
    final b = _bookings
        .where((x) => x.id == id && x.customerId == _customerId)
        .firstOrNull;
    if (b == null) throw StateError('Booking not found for this customer.');
    return b;
  }

  @override
  Future<List<CustomerBooking>> myBookings() async {
    final id = _customerId;
    return _bookings.where((b) => b.customerId == id).toList();
  }

  @override
  Future<CustomerBooking> booking(String id) async => _own(id);
  @override
  Future<List<CustomerBookingHistory>> history(String id) async =>
      _own(id).history;
  @override
  Future<CustomerBooking> create(CustomerBookingDraft draft) async {
    _customerId;
    throw StateError(
      'Booking unavailable: backend quote/tax and hold policies are unconfigured.',
    );
  }

  CustomerBooking _move(
    String id,
    String expected,
    String next,
    String reason,
  ) {
    final b = _own(id);
    if (b.status != expected) throw StateError('Invalid booking transition.');
    final history = [
      ...b.history,
      CustomerBookingHistory(
        expected,
        next,
        DateTime.now().toUtc(),
        'Customer',
        reason,
      ),
    ];
    final updated = CustomerBooking(
      b.id,
      b.customerId,
      b.organizationId,
      b.propertyId,
      b.roomTypeId,
      b.ratePlanId,
      b.checkIn,
      b.checkOut,
      b.quantity,
      b.paymentMode,
      next,
      b.price,
      b.policy,
      b.guests,
      history,
    );
    _bookings[_bookings.indexOf(b)] = updated;
    return updated;
  }

  @override
  Future<CustomerBooking> startOnline(String id) async {
    final b = _own(id);
    if (b.paymentMode != 'Online') throw StateError('Online booking required.');
    return _move(
      id,
      'Held',
      'PendingOnlinePayment',
      'Awaiting verified online payment',
    );
  }

  @override
  Future<CustomerBooking> confirmPayAtHotel(String id) async {
    final b = _own(id);
    if (b.paymentMode != 'PayAtHotel') {
      throw StateError('Pay at Hotel booking required.');
    }
    return _move(id, 'Held', 'Confirmed', 'Pay at Hotel confirmation');
  }

  @override
  Future<CustomerBooking> cancel(String id) async {
    final b = _own(id);
    if (!['PendingOnlinePayment', 'Confirmed'].contains(b.status)) {
      throw StateError('Booking cannot be cancelled.');
    }
    return _move(id, b.status, 'Cancelled', 'Booking cancelled');
  }
}

class MockCustomerProfileRepository implements CustomerProfileRepository {
  MockCustomerProfileRepository(this.auth);
  final MockCustomerAuthRepository auth;
  @override
  Future<CustomerIdentity> profile() async =>
      auth._identity ?? (throw StateError('Sample account required.'));
  @override
  Future<CustomerIdentity> updateDisplayName(String name) async {
    final prior = await profile();
    if (prior.status != 'Active') throw StateError('Inactive account.');
    final next = CustomerIdentity(
      prior.id,
      prior.phone,
      name.trim(),
      prior.status,
      simulated: true,
    );
    auth.setIdentity(next);
    return next;
  }
}

CustomerRepositories createMockCustomerRepositories() {
  final auth = MockCustomerAuthRepository();
  return CustomerRepositories(
    auth,
    MockCustomerDiscoveryRepository(),
    MockCustomerBookingRepository(auth),
    MockCustomerProfileRepository(auth),
  );
}
