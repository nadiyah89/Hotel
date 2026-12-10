import 'customer_models.dart';

abstract interface class CustomerAuthRepository {
  Future<CustomerIdentity?> restore();
  Future<void> requestCode(
    String phone, {
    required void Function() onSent,
    required void Function(String) onError,
    required void Function() onAutoVerified,
  });
  Future<CustomerIdentity> verifyCode(String otp);
  Future<CustomerIdentity> enterSample();
  Future<String?> freshIdToken();
  Future<void> logout();
  bool get simulated;
}

abstract interface class CustomerDiscoveryRepository {
  Future<List<CustomerProperty>> discover({String query = ''});
  Future<CustomerProperty> property(String id);
  Future<CustomerAvailability> availability(
    String roomTypeId,
    DateTime checkIn,
    DateTime checkOut,
  );
  Future<CustomerNightRate?> nightlyBaseRate(String ratePlanId, DateTime date);
}

abstract interface class CustomerBookingRepository {
  Future<List<CustomerBooking>> myBookings();
  Future<CustomerBooking> booking(String id);
  Future<List<CustomerBookingHistory>> history(String id);
  Future<CustomerBooking> create(CustomerBookingDraft draft);
  Future<CustomerBooking> startOnline(String id);
  Future<CustomerBooking> confirmPayAtHotel(String id);
  Future<CustomerBooking> cancel(String id);
}

abstract interface class CustomerProfileRepository {
  Future<CustomerIdentity> profile();
  Future<CustomerIdentity> updateDisplayName(String name);
}

class CustomerRepositories {
  const CustomerRepositories(
    this.auth,
    this.discovery,
    this.bookings,
    this.profile,
  );
  final CustomerAuthRepository auth;
  final CustomerDiscoveryRepository discovery;
  final CustomerBookingRepository bookings;
  final CustomerProfileRepository profile;
}
