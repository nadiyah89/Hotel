import 'contracts.dart';

abstract interface class HSessionRepository {
  Future<HSession?> restore();
  Future<HSession> enterSample();
  Future<void> logout();
  Future<void> logoutAll();
}
abstract interface class HCatalogRepository {
  Future<HSnapshot> load();
  Future<void> createProperty(String orgId,String name);
  Future<void> saveDetails(String propertyId,{required String description,required String address,required String city,required String country,required String timeZone});
  Future<void> addFacility(String propertyId,String code,String name);
  Future<void> addMedia(String propertyId,String kind,String uri,String alt,int order);
  Future<void> addPolicy(String propertyId,String kind,String text,DateTime from);
  Future<void> submitProperty(String propertyId);
  Future<void> addType(String propertyId,String name,int occupancy);
  Future<void> addRoom(String typeId,String number);
  Future<void> setRoomStatus(String roomId,String status);
  Future<void> addMaintenance(String roomId,DateTime start,DateTime end,String reason);
  Future<void> configureInventory(String typeId,DateTime date,int capacity,int manual);
  Future<void> addRate(String typeId,String name,String currency);
  Future<void> saveNight(String rateId,DateTime date,double amount);
  Future<int> availability(String typeId,DateTime start,DateTime end);
}
abstract interface class HBookingRepository {
  Future<HBooking> createBooking(HBookingInput input);
  Future<void> bookingAction(String bookingId,String action);
  Future<void> assignRoom(String bookingId,String roomId);
}
abstract interface class HFinanceRepository {
  // Read-only snapshots: provider capture, refunds and settlement are not mocked.
  Future<HFinance> paymentForBooking(String bookingId);
  Future<List<HFinance>> financialForProperty(String propertyId);
}
abstract interface class HAccessRepository {
  Future<void> addMembership(String staffUserId,String name,String orgId,String role);
  Future<void> deactivateMembership(String membershipId);
  Future<void> assignProperty(String membershipId,String propertyId);
  Future<void> deactivateAssignment(String membershipId,String propertyId);
}
abstract class HotelRepository implements HSessionRepository,HCatalogRepository,HBookingRepository,HFinanceRepository,HAccessRepository {}
