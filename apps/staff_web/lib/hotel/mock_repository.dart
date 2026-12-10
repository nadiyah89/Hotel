import 'contracts.dart';
import 'repository.dart';

class MockHotelRepository extends HotelRepository {
  MockHotelRepository(this.previewRole) {
    HP.forRole(previewRole); // Reject any role outside the four hotel roles.
    _seed();
    final membership=members.firstWhere((m)=>m.role==previewRole);
    _session=HSession(membership.userId,membership.name,membership.orgId,membership.role,
      membership.id,membership.propertyIds,HP.forRole(previewRole));
  }
  final String previewRole;
  late HSession _session;
  bool _entered = false;
  final properties=<HProperty>[]; final facilities=<HFacility>[]; final media=<HMedia>[]; final policies=<HPolicy>[];
  final types=<HType>[]; final rooms=<HRoom>[]; final blocks=<HBlock>[]; final rates=<HRate>[];
  final nights=<HNight>[]; final inventory=<HInventory>[]; final bookings=<HBooking>[];
  final members=<HMember>[]; final finance=<HFinance>[];
  DateTime get base=>hDay(DateTime.now().toUtc());
  DateTime date(int days)=>base.add(Duration(days:days));
  void _seed() {
    properties.addAll([
      HProperty(HId.p1,HId.org1,'The Saffron Courtyard','Published',city:'Jaipur',address:'Sample address, Jaipur',description:'Sample heritage property'),
      HProperty(HId.p2,HId.org1,'Saffron River House','PendingApproval',city:'Udaipur',address:'Sample address, Udaipur'),
      HProperty(HId.p3,HId.org2,'Azure Peak Retreat','Published',city:'Manali'),
    ]);
    types.addAll([HType(HId.t1,HId.p1,'Courtyard King',2),HType(HId.t2,HId.p1,'Heritage Suite',4),HType(HId.t3,HId.p2,'River View',2)]);
    rooms.addAll([
      HRoom('a1000001-0000-4000-8000-000000000001',HId.p1,HId.t1,'101'),
      HRoom('a1000002-0000-4000-8000-000000000002',HId.p1,HId.t1,'102'),
      HRoom('a1000003-0000-4000-8000-000000000003',HId.p1,HId.t1,'103'),
      HRoom('a1000004-0000-4000-8000-000000000004',HId.p1,HId.t2,'201'),
      HRoom('a1000005-0000-4000-8000-000000000005',HId.p2,HId.t3,'301'),
    ]);
    rates.addAll([HRate(HId.r1,HId.p1,HId.t1,'Flexible sample','INR'),HRate(HId.r2,HId.p1,HId.t2,'Flexible sample','INR'),HRate(HId.r3,HId.p2,HId.t3,'Flexible sample','INR')]);
    policies.addAll([HPolicy(hId(),HId.p1,'Cancellation','Sample cancellation text; no commercial policy asserted',date(-1)),HPolicy(hId(),HId.p2,'Cancellation','Sample cancellation text; no commercial policy asserted',date(-1))]);
    facilities.add(HFacility(hId(),HId.p1,'wifi','Wi-Fi'));
    media.add(HMedia(hId(),HId.p1,'Image','https://example.invalid/sample-property.jpg','Sample property image metadata',0));
    for(final day in [date(2),date(3),date(4)]) {
      inventory.add(HInventory(HId.t1,day,3,0,0,reserved:2));
      inventory.add(HInventory(HId.t2,day,1,0,0,reserved:1));
      nights.add(HNight(HId.r1,day,4800)); nights.add(HNight(HId.r2,day,7200));
    }
    for(final day in [date(5),date(6)]) { inventory.add(HInventory(HId.t1,day,3,0,0,reserved:1));inventory.add(HInventory(HId.t2,day,1,0,0,reserved:1)); nights.add(HNight(HId.r1,day,4800));nights.add(HNight(HId.r2,day,7200)); }
    final policy=policies.where((x)=>x.propertyId==HId.p1).toList();
    HBooking booking(String id,String guest,String status,String mode) {
      final b=HBooking(id,HId.customer,HId.p1,HId.t1,HId.r1,date(2),date(4),1,mode,
        HPrice('INR',1,[HNight(HId.r1,date(2),4800),HNight(HId.r1,date(3),4800)],9600),policy,[HGuest(guest,true)],status);
      b.history.add(HHistory(null,'Held',date(-1),'Customer','Inventory held'));
      if(status=='Confirmed') b.history.add(HHistory('Held','Confirmed',date(-1),'Customer','Pay at Hotel confirmation'));
      return b;
    }
    bookings.addAll([
      booking('c0000001-0000-4000-8000-000000000001','Aarohi Sharma','Confirmed','PayAtHotel'),
      booking('c0000002-0000-4000-8000-000000000002','Kabir Mehta','Confirmed','PayAtHotel'),
      HBooking('c0000003-0000-4000-8000-000000000003',HId.customer,HId.p1,HId.t2,HId.r2,date(2),date(4),1,'Online',
        HPrice('INR',1,[HNight(HId.r2,date(2),7200),HNight(HId.r2,date(3),7200)],14400),policy,[HGuest('Ira Nair',true)],'Held'),
      HBooking('c0000004-0000-4000-8000-000000000004',HId.customer,HId.p1,HId.t1,HId.r1,date(5),date(7),1,'PayAtHotel',
        HPrice('INR',1,[HNight(HId.r1,date(5),4800),HNight(HId.r1,date(6),4800)],9600),policy,[HGuest('Mira Shah',true)],'Held'),
      HBooking('c0000005-0000-4000-8000-000000000005',HId.customer,HId.p1,HId.t2,HId.r2,date(5),date(7),1,'Online',
        HPrice('INR',1,[HNight(HId.r2,date(5),7200),HNight(HId.r2,date(6),7200)],14400),policy,[HGuest('Rohan Patel',true)],'PendingOnlinePayment'),
    ]);
    for(final b in bookings.where((x)=>x.history.isEmpty)) { b.history.add(HHistory(null,'Held',date(-1),'Staff','Inventory held · sample fixture')); }
    bookings.last.history.add(HHistory('Held','PendingOnlinePayment',date(-1),'Staff','Awaiting verified online payment'));
    members.addAll([
      HMember('e0000001-0000-4000-8000-000000000001','e1000001-0000-4000-8000-000000000001','Nisha Rao',HId.org1,'OrganizationAdmin',{}),
      HMember('e0000002-0000-4000-8000-000000000002','e1000002-0000-4000-8000-000000000002','Arjun Sen',HId.org1,'HotelManager',{HId.p1}),
      HMember('e0000003-0000-4000-8000-000000000003','e1000003-0000-4000-8000-000000000003','Tara Bose',HId.org1,'FrontDesk',{HId.p1}),
      HMember('e0000004-0000-4000-8000-000000000004','e1000004-0000-4000-8000-000000000004','Dev Khanna',HId.org1,'Accounts',{HId.p1}),
    ]);
    // No captured payments, invoice issuance, fee accrual or settlements are fabricated.
  }
  HSession get _actor {
    final membership=members.where((m)=>m.id==_session.membershipId).firstOrNull;
    if(!_entered||!_session.active||membership?.active!=true) throw StateError('Active sample membership required.');
    return _session;
  }
  HProperty _property(String id,String permission) {
    final p=properties.where((x)=>x.id==id).firstOrNull;
    if(p==null||!_actor.canProperty(p,permission)) throw StateError('Property scope or permission denied.');
    return p;
  }
  HType _type(String id,String permission) { final t=types.where((x)=>x.id==id).firstOrNull; if(t==null) throw StateError('Room type not found.'); _property(t.propertyId,permission); return t; }
  HRoom _room(String id,String permission) { final r=rooms.where((x)=>x.id==id).firstOrNull; if(r==null) throw StateError('Room not found.'); _property(r.propertyId,permission); return r; }
  HBooking _booking(String id,String permission) { final b=bookings.where((x)=>x.id==id).firstOrNull; if(b==null) throw StateError('Booking not found.'); _property(b.propertyId,permission); return b; }
  HMember _member(String id) { final m=members.where((x)=>x.id==id).firstOrNull; if(m==null||m.orgId!=_actor.orgId||!_actor.can(HP.staff)) throw StateError('Membership scope or permission denied.'); return m; }
  @override Future<HSession?> restore() async=>_entered?_session:null;
  @override Future<HSession> enterSample() async { _entered=true; return _session; }
  @override Future<void> logout() async { _entered=false; }
  @override Future<void> logoutAll() async { _entered=false; }
  @override Future<HSnapshot> load() async {
    final a=_actor; final ps=properties.where((p)=>p.active&&p.orgId==a.orgId&&(a.role=='OrganizationAdmin'||a.propertyIds.contains(p.id))).toList();
    final ids=ps.map((p)=>p.id).toSet(), typeIds=types.where((t)=>ids.contains(t.propertyId)).map((t)=>t.id).toSet();
    final canBooking=a.can(HP.bookingRead), canStaff=a.can(HP.staff);
    return HSnapshot(ps,facilities.where((x)=>ids.contains(x.propertyId)).toList(),media.where((x)=>ids.contains(x.propertyId)).toList(),policies.where((x)=>ids.contains(x.propertyId)).toList(),
      types.where((x)=>ids.contains(x.propertyId)).toList(),rooms.where((x)=>ids.contains(x.propertyId)).toList(),blocks.where((x)=>rooms.any((r)=>r.id==x.roomId&&ids.contains(r.propertyId))).toList(),
      rates.where((x)=>ids.contains(x.propertyId)).toList(),nights.where((x)=>rates.any((r)=>r.id==x.rateId&&ids.contains(r.propertyId))).toList(),inventory.where((x)=>typeIds.contains(x.typeId)).toList(),
      canBooking?bookings.where((x)=>ids.contains(x.propertyId)).toList():[],canStaff?members.where((x)=>x.orgId==a.orgId).toList():[],finance.where((x)=>x.orgId==a.orgId&&x.propertyId!=null&&ids.contains(x.propertyId)).toList());
  }
  @override Future<void> createProperty(String orgId,String name) async {
    if(!_actor.can(HP.orgManage)||_actor.role!='OrganizationAdmin'||orgId!=_actor.orgId||name.trim().isEmpty) throw StateError('Organization property creation denied.');
    properties.add(HProperty(hId(),orgId,name.trim(),'Draft'));
  }
  @override Future<void> saveDetails(String id,{required String description,required String address,required String city,required String country,required String timeZone}) async {
    final p=_property(id,HP.propertyEdit); if(address.trim().isEmpty||city.trim().isEmpty||country.length!=2||timeZone.trim().isEmpty) throw ArgumentError('Address, city, country code and time zone required.');
    p.description=description.trim();p.address=address.trim();p.city=city.trim();p.country=country.toUpperCase();p.timeZone=timeZone.trim();
  }
  @override Future<void> addFacility(String id,String code,String name) async { _property(id,HP.propertyEdit); if(code.trim().isEmpty||name.trim().isEmpty) throw ArgumentError('Code and name required.'); facilities.add(HFacility(hId(),id,code.trim(),name.trim())); }
  @override Future<void> addMedia(String id,String kind,String uri,String alt,int order) async { _property(id,HP.propertyEdit); if(!['Image','Video'].contains(kind)||Uri.tryParse(uri)?.scheme!='https'||alt.trim().isEmpty||order<0) throw ArgumentError('HTTPS media, alt text and valid order required.'); media.add(HMedia(hId(),id,kind,uri,alt.trim(),order)); }
  @override Future<void> addPolicy(String id,String kind,String text,DateTime from) async { _property(id,HP.propertyEdit); if(!['CheckIn','CheckOut','Cancellation','HouseRules'].contains(kind)||text.trim().isEmpty) throw ArgumentError('Policy kind and text required.'); policies.add(HPolicy(hId(),id,kind,text.trim(),hDay(from))); }
  @override Future<void> submitProperty(String id) async { final p=_property(id,HP.propertySubmit); if(p.publication!='Draft') throw StateError('Only Draft can be submitted.'); p.publication='PendingApproval'; }
  @override Future<void> addType(String id,String name,int occupancy) async { _property(id,HP.inventoryEdit); if(name.trim().isEmpty||occupancy<=0) throw ArgumentError('Name and positive occupancy required.'); types.add(HType(hId(),id,name.trim(),occupancy)); }
  @override Future<void> addRoom(String typeId,String number) async { final t=_type(typeId,HP.inventoryEdit); if(!t.active||number.trim().isEmpty) throw ArgumentError('Active room type and number required.'); if(rooms.any((r)=>r.propertyId==t.propertyId&&r.number.toLowerCase()==number.trim().toLowerCase())) throw StateError('Room number already exists at this property.'); rooms.add(HRoom(hId(),t.propertyId,typeId,number.trim())); }
  @override Future<void> setRoomStatus(String roomId,String status) async {
    final r=_room(roomId,HP.inventoryEdit); if(!['Available','OutOfService','Retired'].contains(status)) throw ArgumentError('Invalid room status.');
    if(status!='Available'&&bookings.any((b)=>b.assigned.contains(roomId)&&b.end.isAfter(base)&&!['Cancelled','Expired'].contains(b.status))) throw StateError('Active assignment prevents status change.');
    final active=rooms.where((x)=>x.typeId==r.typeId&&(x.id==r.id?status:x.status)=='Available').length;
    for(final day in inventory.where((x)=>x.typeId==r.typeId)) {
      final capacity=day.capacity<active?day.capacity:active;
      final blocked=blocks.where((b)=>b.covers(day.date)&&rooms.any((x)=>x.id==b.roomId&&x.typeId==r.typeId&&(x.id==r.id?status:x.status)=='Available')).map((b)=>b.roomId).toSet().length;
      final maintenance=blocked>capacity?capacity:blocked;
      if(capacity-day.manual-maintenance<day.reserved) throw StateError('Reserved capacity prevents status change.');
    }
    r.status=status; for(final day in inventory.where((x)=>x.typeId==r.typeId)) {
      if(day.capacity>active) day.capacity=active;
      final blocked=blocks.where((b)=>b.covers(day.date)&&rooms.any((x)=>x.id==b.roomId&&x.typeId==r.typeId&&x.status=='Available')).map((b)=>b.roomId).toSet().length;
      day.maintenance=blocked>day.capacity?day.capacity:blocked;
    }
  }
  @override Future<void> addMaintenance(String roomId,DateTime start,DateTime end,String reason) async {
    final r=_room(roomId,HP.inventoryEdit); start=hDay(start);end=hDay(end); if(!end.isAfter(start)||reason.trim().isEmpty) throw ArgumentError('Valid dates and reason required.');
    if(bookings.any((b)=>b.assigned.contains(roomId)&&!['Cancelled','Expired'].contains(b.status)&&hOverlap(b.start,b.end,start,end))) throw StateError('Maintenance overlaps assigned stay.');
    final touched=inventory.where((d)=>d.typeId==r.typeId&&!d.date.isBefore(start)&&d.date.isBefore(end)).toList();
    final updates=<HInventory,int>{};
    for(final d in touched) {
      final blocked={roomId,...blocks.where((b)=>b.covers(d.date)&&rooms.any((x)=>x.id==b.roomId&&x.typeId==r.typeId&&x.status=='Available')).map((b)=>b.roomId)}.length;
      final maintenance=blocked>d.capacity?d.capacity:blocked;
      if(d.capacity-d.manual-maintenance<d.reserved) throw StateError('Maintenance would exceed sellable capacity.');
      updates[d]=maintenance;
    }
    blocks.add(HBlock(hId(),roomId,start,end,reason.trim())); for(final entry in updates.entries) { entry.key.maintenance=entry.value; }
  }
  @override Future<void> configureInventory(String typeId,DateTime date,int capacity,int manual) async {
    final t=_type(typeId,HP.inventoryEdit);date=hDay(date);if(!t.active||date.isBefore(base)) throw ArgumentError('Active type and current/future date required.');
    final active=rooms.where((r)=>r.typeId==typeId&&r.status=='Available').length;
    if(capacity<0||capacity>active||manual<0) throw ArgumentError('Capacity exceeds available physical rooms.');
    final blocked=blocks.where((b)=>b.covers(date)&&rooms.any((r)=>r.id==b.roomId&&r.typeId==typeId&&r.status=='Available')).map((b)=>b.roomId).toSet().length;
    final maintenance=blocked>capacity?capacity:blocked;
    final existing=inventory.where((d)=>d.typeId==typeId&&d.date==date).firstOrNull;
    if(capacity-manual-maintenance<(existing?.reserved??0)) throw StateError('Blocks and reservations exceed capacity.');
    if(existing==null) { inventory.add(HInventory(typeId,date,capacity,manual,maintenance)); } else { existing.capacity=capacity;existing.manual=manual;existing.maintenance=maintenance; }
  }
  @override Future<void> addRate(String typeId,String name,String currency) async { final t=_type(typeId,HP.pricingEdit); if(!t.active||name.trim().isEmpty||currency.length!=3||!RegExp(r'^[A-Za-z]{3}$').hasMatch(currency)) throw ArgumentError('Active type, name and ISO currency required.'); rates.add(HRate(hId(),t.propertyId,typeId,name.trim(),currency.toUpperCase())); }
  @override Future<void> saveNight(String rateId,DateTime date,double amount) async {
    final r=rates.where((x)=>x.id==rateId).firstOrNull;if(r==null) throw StateError('Rate plan not found.');_property(r.propertyId,HP.pricingEdit);date=hDay(date);
    if(!r.active||date.isBefore(base)||amount<0||(amount*100).roundToDouble()!=amount*100) throw ArgumentError('Active plan, future date and two-decimal nonnegative amount required.');
    nights.removeWhere((x)=>x.rateId==rateId&&x.date==date); nights.add(HNight(rateId,date,amount));
  }
  @override Future<int> availability(String typeId,DateTime start,DateTime end) async {
    _type(typeId,HP.inventoryRead);start=hDay(start);end=hDay(end);if(!end.isAfter(start)) throw ArgumentError('Check-out must follow check-in.');
    var min=1<<30; for(var d=start;d.isBefore(end);d=d.add(const Duration(days:1))) { final row=inventory.where((x)=>x.typeId==typeId&&x.date==d).firstOrNull; final available=row?.available??0; if(available<min) min=available; } return min;
  }
  @override Future<HBooking> createBooking(HBookingInput input) async {
    _property(input.propertyId,HP.bookingCreate);
    throw StateError('Staff booking creation is unavailable: backend quote/tax rules and hold duration are unconfigured.');
  }
  @override Future<void> bookingAction(String id,String action) async {
    final permission=switch(action){'StartOnline'||'ConfirmPayAtHotel'=>HP.bookingModify,'Cancel'=>HP.bookingCancel,'CheckIn'=>HP.checkIn,'CheckOut'||'Complete'=>HP.checkOut,_=>throw ArgumentError('Unsupported booking action')};
    final b=_booking(id,permission); final prior=b.status;
    switch(action){
      case 'StartOnline': if(prior!='Held'||b.mode!='Online') throw StateError('Active online hold required.'); b.status='PendingOnlinePayment';break;
      case 'ConfirmPayAtHotel': if(prior!='Held'||b.mode!='PayAtHotel') throw StateError('Active Pay at Hotel hold required.');b.status='Confirmed';break;
      case 'Cancel': if(!['PendingOnlinePayment','Confirmed'].contains(prior)) throw StateError('Booking cannot be cancelled.');b.status='Cancelled';for(var d=b.start;d.isBefore(b.end);d=d.add(const Duration(days:1))){final day=inventory.where((x)=>x.typeId==b.typeId&&x.date==d).firstOrNull;if(day!=null&&day.reserved>=b.quantity)day.reserved-=b.quantity;}b.assigned.clear();break;
      case 'CheckIn': if(prior!='Confirmed'||b.assigned.length!=b.quantity) throw StateError('Confirmed booking with every room assigned required.');b.status='CheckedIn';b.checkedIn=DateTime.now().toUtc();break;
      case 'CheckOut': if(prior!='CheckedIn') throw StateError('Checked-in booking required.');b.status='CheckedOut';b.checkedOut=DateTime.now().toUtc();break;
      case 'Complete': if(prior!='CheckedOut') throw StateError('Checked-out booking required.');b.status='Completed';b.completed=DateTime.now().toUtc();break;
    }
    b.history.add(HHistory(prior,b.status,DateTime.now().toUtc(),'Staff',switch(action){'StartOnline'=>'Awaiting verified online payment','ConfirmPayAtHotel'=>'Pay at Hotel confirmation','Cancel'=>'Booking cancelled','CheckIn'=>'Checked in','CheckOut'=>'Checked out',_=>'Stay completed'}));
  }
  @override Future<void> assignRoom(String bookingId,String roomId) async {
    final b=_booking(bookingId,HP.assign),r=_room(roomId,HP.inventoryRead);
    if(b.status!='Confirmed'||r.propertyId!=b.propertyId||r.typeId!=b.typeId||r.status!='Available'||b.assigned.length>=b.quantity) throw StateError('Confirmed booking and matching available room required.');
    if(blocks.any((x)=>x.roomId==roomId&&hOverlap(x.start,x.end,b.start,b.end))) throw StateError('Room blocked for maintenance.');
    if(bookings.any((x)=>x.id!=b.id&&x.assigned.contains(roomId)&&!['Cancelled','Expired'].contains(x.status)&&hOverlap(x.start,x.end,b.start,b.end))) throw StateError('Overlapping room assignment.');
    if(b.assigned.contains(roomId)) throw StateError('Room already assigned.'); b.assigned.add(roomId);
  }
  @override Future<List<HFinance>> financialForProperty(String propertyId) async { _property(propertyId,HP.bookingFeeRead); return finance.where((x)=>x.propertyId==propertyId).toList(); }
  @override Future<HFinance> paymentForBooking(String bookingId) async {
    final b=_booking(bookingId,HP.paymentRead);
    if(b.mode!='Online'||b.status!='PendingOnlinePayment') throw StateError('Online payment record not found; Pay at Hotel is not an online payment.');
    final existing=finance.where((x)=>x.stream=='CustomerRoomPayment'&&x.label==bookingId).firstOrNull;
    if(existing!=null)return existing;
    final payment=HFinance(hId(),_property(b.propertyId,HP.paymentRead).orgId,b.propertyId,'CustomerRoomPayment',bookingId,'Pending',b.price.currency,b.price.total);
    finance.add(payment);return payment;
  }
  @override Future<void> addMembership(String userId,String name,String orgId,String role) async {
    if(!_actor.can(HP.staff)||_actor.role!='OrganizationAdmin'||orgId!=_actor.orgId||!['OrganizationAdmin','HotelManager','FrontDesk','Accounts'].contains(role)||!RegExp(r'^[0-9a-fA-F-]{36}$').hasMatch(userId)||name.trim().isEmpty) throw StateError('Membership creation denied or invalid.');
    if(members.any((m)=>m.userId==userId&&m.orgId==orgId&&m.active)) throw StateError('Active membership already exists.');
    // API also requires an existing active StaffUser; the mock accepts only known sample user IDs.
    if(!members.any((m)=>m.userId==userId)) throw StateError('Existing active staff user required; staff-user search is unavailable.');
    members.add(HMember(hId(),userId,name.trim(),orgId,role,{}));
  }
  @override Future<void> deactivateMembership(String id) async { final m=_member(id);if(!m.active) throw StateError('Membership already inactive.');m.active=false; }
  @override Future<void> assignProperty(String id,String propertyId) async { final m=_member(id); final p=properties.where((x)=>x.id==propertyId).firstOrNull; if(!m.active||!['HotelManager','FrontDesk','Accounts'].contains(m.role)||p==null||!p.active||p.orgId!=m.orgId||m.propertyIds.contains(propertyId)) throw StateError('Property assignment denied.');m.propertyIds.add(propertyId); }
  @override Future<void> deactivateAssignment(String id,String propertyId) async { final m=_member(id);if(!m.propertyIds.remove(propertyId)) throw StateError('Assignment not found.'); }
}
