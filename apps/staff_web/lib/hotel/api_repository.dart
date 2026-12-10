import 'contracts.dart';
import 'repository.dart';

/// Inject an authenticated transport that adds the staff access token and
/// refresh-cookie CSRF header. It must propagate API 401/403/409 unchanged.
abstract interface class HotelTransport {
  Future<Object?> send(String method,String path,{Map<String,Object?>? body});
}

class ApiHotelRepository extends HotelRepository {
  ApiHotelRepository(this.http);
  final HotelTransport http;
  HSession? _session;
  Future<void> _call(String method,String path,{Map<String,Object?>? body}) async { await http.send(method,path,body:body); }
  String _day(DateTime d)=>'${d.year.toString().padLeft(4,'0')}-${d.month.toString().padLeft(2,'0')}-${d.day.toString().padLeft(2,'0')}';
  @override Future<HSession?> restore() async {
    final response=await http.send('GET','/api/v1/staff-auth/me');
    if(response is! Map) throw StateError('Invalid staff profile response.');
    final memberships=response['memberships'];
    if(memberships is! List) throw StateError('Membership context missing.');
    for(final item in memberships) {
      if(item is! Map) continue;
      final role=item['role']?.toString()??'';
      if(!['OrganizationAdmin','HotelManager','FrontDesk','Accounts'].contains(role)) continue;
      final org=item['organizationId']?.toString(); if(org==null) continue;
      _session=HSession(response['id'].toString(),response['displayName']?.toString()??'',org,role,
        '',(item['propertyIds'] as List? ?? []).map((x)=>x.toString()).toSet(),
        (item['permissions'] as List? ?? []).map((x)=>x.toString()).toSet());
      return _session;
    }
    return null;
  }
  @override Future<HSession> enterSample()=>Future.error(UnsupportedError('Sample sign-in is unavailable in API mode. Use staff Identity login and MFA.'));
  @override Future<void> logout() async { await _call('POST','/api/v1/staff-auth/logout');_session=null; }
  @override Future<void> logoutAll() async { await _call('POST','/api/v1/staff-auth/logout-all');_session=null; }
  @override Future<HSnapshot> load()=>Future.error(UnsupportedError('Property, room-type, rate-plan and membership lists are absent. Supply authorized known IDs or list contracts before enabling full API mode.'));
  @override Future<void> createProperty(String orgId,String name)=>_call('POST','/api/v1/organizations/$orgId/properties',body:{'name':name});
  @override Future<void> saveDetails(String id,{required String description,required String address,required String city,required String country,required String timeZone})=>_call('PUT','/api/v1/properties/$id/details',body:{'description':description,'address':address,'city':city,'countryCode':country,'timeZoneId':timeZone});
  @override Future<void> addFacility(String id,String code,String name)=>_call('POST','/api/v1/properties/$id/facilities',body:{'code':code,'name':name});
  @override Future<void> addMedia(String id,String kind,String uri,String alt,int order)=>_call('POST','/api/v1/properties/$id/media',body:{'kind':kind,'uri':uri,'altText':alt,'sortOrder':order});
  @override Future<void> addPolicy(String id,String kind,String text,DateTime from)=>_call('POST','/api/v1/properties/$id/policies',body:{'kind':kind,'text':text,'effectiveFrom':_day(from)});
  @override Future<void> submitProperty(String id)=>_call('POST','/api/v1/properties/$id/submit-approval');
  @override Future<void> addType(String id,String name,int occupancy)=>_call('POST','/api/v1/properties/$id/room-types',body:{'name':name,'maxOccupancy':occupancy});
  @override Future<void> addRoom(String typeId,String number)=>_call('POST','/api/v1/room-types/$typeId/rooms',body:{'number':number});
  @override Future<void> setRoomStatus(String roomId,String status)=>_call('PUT','/api/v1/rooms/$roomId/status',body:{'status':status});
  @override Future<void> addMaintenance(String roomId,DateTime start,DateTime end,String reason)=>_call('POST','/api/v1/rooms/$roomId/maintenance-blocks',body:{'startDate':_day(start),'endDateExclusive':_day(end),'reason':reason});
  @override Future<void> configureInventory(String typeId,DateTime date,int capacity,int manual)=>_call('PUT','/api/v1/room-types/$typeId/inventory/${_day(date)}',body:{'physicalCapacity':capacity,'manualBlocked':manual});
  @override Future<void> addRate(String typeId,String name,String currency)=>_call('POST','/api/v1/room-types/$typeId/rate-plans',body:{'name':name,'currencyCode':currency});
  @override Future<void> saveNight(String rateId,DateTime date,double amount)=>_call('PUT','/api/v1/rate-plans/$rateId/nightly-prices/${_day(date)}',body:{'baseAmount':amount});
  @override Future<int> availability(String typeId,DateTime start,DateTime end) async {
    final response=await http.send('GET','/api/v1/room-types/$typeId/availability?checkIn=${_day(start)}&checkOut=${_day(end)}');
    if(response is! Map || response['availableRooms'] is! num) throw StateError('Invalid availability response.');
    return (response['availableRooms'] as num).toInt();
  }
  @override Future<HBooking> createBooking(HBookingInput input)=>Future.error(UnsupportedError('Backend booking quote/tax and hold policy are unconfigured.'));
  @override Future<void> bookingAction(String id,String action) {
    final suffix=switch(action){'StartOnline'=>'start-online-payment','ConfirmPayAtHotel'=>'confirm-pay-at-hotel','Cancel'=>'cancel','CheckIn'=>'check-in','CheckOut'=>'check-out','Complete'=>'complete',_=>throw ArgumentError('Unknown booking action')};
    return _call('POST','/api/v1/bookings/$id/$suffix');
  }
  @override Future<void> assignRoom(String bookingId,String roomId)=>_call('POST','/api/v1/bookings/$bookingId/room-assignments',body:{'roomId':roomId});
  @override Future<HFinance> paymentForBooking(String bookingId) async {
    final raw=await http.send('GET','/api/v1/bookings/$bookingId/payment');
    if(raw is! Map) throw StateError('Invalid customer payment response.');
    final money=raw['amount'];
    return HFinance(raw['id'].toString(),raw['organizationId'].toString(),raw['propertyId']?.toString(),
      'CustomerRoomPayment',bookingId,raw['status'].toString(),
      money is Map?money['currency']?.toString():null,money is Map&&money['amount'] is num?(money['amount'] as num).toDouble():null);
  }
  @override Future<List<HFinance>> financialForProperty(String propertyId) async {
    final result=<HFinance>[];
    if(_session?.can(HP.bookingFeeRead)==true){
      final raw=await http.send('GET','/api/v1/properties/$propertyId/booking-fees');
      if(raw is List) { for(final item in raw.whereType<Map>()) {
        final money=item['amount'];
        result.add(HFinance(item['id'].toString(),item['organizationId'].toString(),propertyId,
          'HotelBookingFee',item['bookingId'].toString(),item['isApprovedRate']==true?'Approved rate':'Unapproved rate',
          money is Map?money['currency']?.toString():null,money is Map&&money['amount'] is num?(money['amount'] as num).toDouble():null));
      } }
    }
    if(_session?.can(HP.reconcile)==true){
      final raw=await http.send('GET','/api/v1/properties/$propertyId/finance/ledger');
      if(raw is List) { for(final item in raw.whereType<Map>()) {
        final money=item['amount'];
        result.add(HFinance(item['id'].toString(),item['organizationId'].toString(),propertyId,
          item['stream'].toString(),item['sourceId'].toString(),item['direction'].toString(),
          money is Map?money['currency']?.toString():null,money is Map&&money['amount'] is num?(money['amount'] as num).toDouble():null));
      } }
    }
    return result;
  }
  @override Future<void> addMembership(String userId,String name,String orgId,String role)=>_call('POST','/api/v1/organizations/$orgId/staff-memberships',body:{'staffUserId':userId,'role':role});
  @override Future<void> deactivateMembership(String id)=>_call('POST','/api/v1/staff-memberships/$id/deactivate');
  @override Future<void> assignProperty(String id,String propertyId)=>_call('POST','/api/v1/staff-memberships/$id/property-assignments',body:{'propertyId':propertyId});
  @override Future<void> deactivateAssignment(String id,String propertyId)=>Future.error(UnsupportedError('API deactivation requires assignment ID, not property ID; assignment listing is unavailable.'));
}
