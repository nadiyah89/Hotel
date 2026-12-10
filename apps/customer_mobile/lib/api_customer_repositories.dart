import 'dart:convert';
import 'package:http/http.dart' as http;
import 'customer_auth.dart';
import 'customer_models.dart';
import 'customer_repositories.dart';
import 'mock_customer_repositories.dart';

class CustomerSessionExpired implements Exception {
  const CustomerSessionExpired();
  @override
  String toString() => 'Customer session expired or rejected. Sign in again.';
}

class FirebaseCustomerAuthRepository implements CustomerAuthRepository {
  FirebaseCustomerAuthRepository(this.source);
  final FirebaseTestCustomerAuth source;
  @override
  bool get simulated => false;
  CustomerIdentity _map(CustomerSession s) => CustomerIdentity(
    s.id,
    s.phoneNumber,
    s.displayName,
    s.status,
    simulated: false,
  );
  @override
  Future<CustomerIdentity?> restore() async {
    final s = await source.restore();
    return s == null ? null : _map(s);
  }

  @override
  Future<void> requestCode(
    String phone, {
    required void Function() onSent,
    required void Function(String) onError,
    required void Function() onAutoVerified,
  }) => source.sendCode(
    phone,
    onCodeSent: onSent,
    onError: onError,
    onAutoVerified: onAutoVerified,
  );
  @override
  Future<CustomerIdentity> verifyCode(String otp) async =>
      _map(await source.verifyCode(otp));
  @override
  Future<CustomerIdentity> enterSample() => Future.error(
    UnsupportedError('Firebase mode requires a verified test phone OTP.'),
  );
  @override
  Future<String?> freshIdToken() => source.freshIdToken();
  @override
  Future<void> logout() => source.logout();
}

class ApiCustomerRepository
    implements
        CustomerDiscoveryRepository,
        CustomerBookingRepository,
        CustomerProfileRepository {
  ApiCustomerRepository(this.auth, {http.Client? client, String? baseUrl})
    : _client = client ?? http.Client(),
      _base = (baseUrl ?? apiBaseUrl).replaceAll(RegExp(r'/$'), '');
  final CustomerAuthRepository auth;
  final http.Client _client;
  final String _base;
  Future<Object?> _request(
    String method,
    String path, {
    Object? body,
    bool anonymous = false,
  }) async {
    if (_base.isEmpty) throw StateError('API_BASE_URL is not configured.');
    final token = anonymous ? null : await auth.freshIdToken();
    if (!anonymous && (token == null || token.isEmpty)) {
      throw const CustomerSessionExpired();
    }
    final uri = Uri.parse('$_base$path');
    final headers = <String, String>{
      if (token != null) 'Authorization': 'Bearer $token',
      if (body != null) 'Content-Type': 'application/json',
    };
    final response = switch (method) {
      'GET' => await _client.get(uri, headers: headers),
      'POST' => await _client.post(
        uri,
        headers: headers,
        body: body == null ? null : jsonEncode(body),
      ),
      'PATCH' => await _client.patch(
        uri,
        headers: headers,
        body: body == null ? null : jsonEncode(body),
      ),
      _ => throw ArgumentError('Unsupported HTTP method'),
    };
    if (response.statusCode == 401 || response.statusCode == 403) {
      if (!anonymous) await auth.logout();
      throw const CustomerSessionExpired();
    }
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw StateError('API request failed (${response.statusCode}).');
    }
    return response.body.isEmpty ? null : jsonDecode(response.body);
  }

  Map<String, dynamic> _map(Object? value) => value is Map<String, dynamic>
      ? value
      : throw StateError('Invalid API response.');
  List<dynamic> _list(Object? value) => value is List<dynamic>
      ? value
      : throw StateError('Invalid API list response.');
  double _num(Object? value) => value is num
      ? value.toDouble()
      : throw StateError('Invalid API money value.');
  DateTime _date(Object? value) => DateTime.parse(value.toString());
  CustomerBooking _booking(Object? response) {
    final b = _map(response),
        price = _map(b['price']),
        policy = _map(b['policies']);
    CustomerMoneyLine line(Object? x) {
      final m = _map(x);
      return CustomerMoneyLine(m['code'].toString(), _num(m['amount']));
    }

    final nightly = _list(price['nightlyRates']).map((x) {
      final m = _map(x);
      return CustomerNightRate(_date(m['date']), _num(m['baseAmountPerRoom']));
    }).toList();
    final policies = _list(policy['policies']).map((x) {
      final m = _map(x);
      return CustomerPolicy(
        m['sourcePolicyId'].toString(),
        m['kind'].toString(),
        m['text'].toString(),
        _date(m['effectiveFrom']),
      );
    }).toList();
    return CustomerBooking(
      b['id'].toString(),
      b['customerId'].toString(),
      b['organizationId'].toString(),
      b['propertyId'].toString(),
      b['roomTypeId'].toString(),
      b['ratePlanId'].toString(),
      _date(b['checkIn']),
      _date(b['checkOut']),
      (b['roomQuantity'] as num).toInt(),
      b['paymentMode'].toString(),
      b['status'].toString(),
      CustomerPriceSnapshot(
        price['currencyCode'].toString(),
        (price['roomQuantity'] as num).toInt(),
        nightly,
        _list(price['taxes']).map(line).toList(),
        _list(price['charges']).map(line).toList(),
        _num(price['baseTotal']),
        _num(price['taxTotal']),
        _num(price['chargeTotal']),
        _num(price['grandTotal']),
      ),
      CustomerPolicySnapshot(policies),
      _list(b['guests']).map((x) {
        final m = _map(x);
        return CustomerBookingGuest(
          m['name'].toString(),
          m['isPrimary'] == true,
        );
      }).toList(),
      const [],
    );
  }

  @override
  Future<List<CustomerProperty>> discover({String query = ''}) => Future.error(
    UnsupportedError('Public property-list endpoint does not exist.'),
  );
  @override
  Future<CustomerProperty> property(String id) => Future.error(
    UnsupportedError('Public property-detail endpoint does not exist.'),
  );
  @override
  Future<CustomerNightRate?> nightlyBaseRate(
    String ratePlanId,
    DateTime date,
  ) => Future.error(
    UnsupportedError('Public nightly-pricing endpoint does not exist.'),
  );
  @override
  Future<CustomerAvailability> availability(
    String roomTypeId,
    DateTime checkIn,
    DateTime checkOut,
  ) async {
    final path =
        '/api/v1/discovery/room-types/$roomTypeId/availability?checkIn=${apiDate(checkIn)}&checkOut=${apiDate(checkOut)}';
    final m = _map(await _request('GET', path, anonymous: true));
    return CustomerAvailability(
      m['roomTypeId'].toString(),
      _date(m['checkIn']),
      _date(m['checkOut']),
      (m['availableRooms'] as num).toInt(),
      _list(m['nights']).map((x) {
        final n = _map(x);
        return CustomerAvailabilityNight(
          _date(n['date']),
          (n['sellable'] as num).toInt(),
          (n['reserved'] as num).toInt(),
          (n['available'] as num).toInt(),
        );
      }).toList(),
    );
  }

  @override
  Future<List<CustomerBooking>> myBookings() async => _list(
    await _request('GET', '/api/v1/customer/bookings/'),
  ).map(_booking).toList();
  @override
  Future<CustomerBooking> booking(String id) async =>
      _booking(await _request('GET', '/api/v1/customer/bookings/$id'));
  @override
  Future<List<CustomerBookingHistory>> history(String id) async =>
      _list(await _request('GET', '/api/v1/customer/bookings/$id/history')).map(
        (x) {
          final h = _map(x);
          return CustomerBookingHistory(
            h['from']?.toString(),
            h['to'].toString(),
            _date(h['changedAtUtc']),
            h['actorKind'].toString(),
            h['reason'].toString(),
          );
        },
      ).toList();
  @override
  Future<CustomerBooking> create(CustomerBookingDraft draft) => Future.error(
    UnsupportedError(
      'Backend tax/quote and inventory-hold policies are unconfigured; booking creation is disabled.',
    ),
  );
  Future<CustomerBooking> _change(String id, String action) async =>
      _booking(await _request('POST', '/api/v1/customer/bookings/$id/$action'));
  @override
  Future<CustomerBooking> startOnline(String id) =>
      _change(id, 'start-online-payment');
  @override
  Future<CustomerBooking> confirmPayAtHotel(String id) =>
      _change(id, 'confirm-pay-at-hotel');
  @override
  Future<CustomerBooking> cancel(String id) => _change(id, 'cancel');
  CustomerIdentity _profile(Object? response) {
    final m = _map(response);
    return CustomerIdentity(
      m['id'].toString(),
      m['phoneNumber'].toString(),
      m['displayName'].toString(),
      m['status'].toString(),
      simulated: false,
    );
  }

  @override
  Future<CustomerIdentity> profile() async =>
      _profile(await _request('GET', '/api/v1/customer/me'));
  @override
  Future<CustomerIdentity> updateDisplayName(String name) async => _profile(
    await _request('PATCH', '/api/v1/customer/me', body: {'displayName': name}),
  );
}

CustomerRepositories createFirebaseCustomerRepositories() {
  final auth = FirebaseCustomerAuthRepository(FirebaseTestCustomerAuth());
  final api = ApiCustomerRepository(auth);
  return CustomerRepositories(
    auth,
    MockCustomerDiscoveryRepository(),
    api,
    api,
  );
}
