import 'dart:math';

abstract final class HId {
  static const org1='a0000001-0000-4000-8000-000000000001', org2='a0000002-0000-4000-8000-000000000002';
  static const p1='b0000001-0000-4000-8000-000000000001', p2='b0000002-0000-4000-8000-000000000002', p3='b0000003-0000-4000-8000-000000000003';
  static const t1='f0000001-0000-4000-8000-000000000001', t2='f0000002-0000-4000-8000-000000000002', t3='f0000003-0000-4000-8000-000000000003';
  static const r1='f1000001-0000-4000-8000-000000000001', r2='f1000002-0000-4000-8000-000000000002', r3='f1000003-0000-4000-8000-000000000003';
  static const customer='c1000001-0000-4000-8000-000000000001';
}

abstract final class HP {
  static const orgRead='organization.read', orgManage='organization.manage', staff='organization.staff.manage';
  static const propertyRead='property.read', propertyEdit='property.configure', propertySubmit='property.submitApproval';
  static const inventoryRead='inventory.read', inventoryEdit='inventory.manage', pricingRead='pricing.read', pricingEdit='pricing.manage';
  static const bookingRead='booking.read', bookingCreate='booking.createStaff', bookingModify='booking.modify', bookingCancel='booking.cancelStaff';
  static const assign='stay.assignRoom', checkIn='stay.checkIn', checkOut='stay.checkOut';
  static const paymentRead='customerPayment.read', refundRequest='refund.request', subscriptionRead='subscription.read', bookingFeeRead='bookingFee.read', reconcile='finance.reconcile';
  static Set<String> forRole(String role) => switch(role) {
    'OrganizationAdmin' => {orgRead,orgManage,staff,propertyRead,propertyEdit,propertySubmit,inventoryRead,inventoryEdit,pricingRead,pricingEdit,bookingRead,bookingCreate,bookingModify,bookingCancel,assign,checkIn,checkOut,paymentRead,refundRequest,subscriptionRead,bookingFeeRead,reconcile},
    'HotelManager' => {propertyRead,propertyEdit,propertySubmit,inventoryRead,inventoryEdit,pricingRead,pricingEdit,bookingRead,bookingCreate,bookingModify,bookingCancel,assign,checkIn,checkOut,paymentRead,refundRequest,bookingFeeRead},
    'FrontDesk' => {propertyRead,inventoryRead,pricingRead,bookingRead,bookingCreate,bookingModify,assign,checkIn,checkOut},
    'Accounts' => {propertyRead,paymentRead,refundRequest,subscriptionRead,bookingFeeRead,reconcile},
    _ => throw ArgumentError('Unsupported hotel role'),
  };
}

class HSession {
  HSession(this.id,this.name,this.orgId,this.role,this.membershipId,this.propertyIds,this.permissions,{this.active=true});
  final String id,name,orgId,role,membershipId;
  final Set<String> propertyIds,permissions;
  bool active;
  bool can(String code)=>active&&permissions.contains(code);
  bool canProperty(HProperty p,String code)=>can(code)&&p.active&&p.orgId==orgId&&(role=='OrganizationAdmin'||propertyIds.contains(p.id));
}
class HProperty {
  HProperty(this.id,this.orgId,this.name,this.publication,{this.active=true,this.description='',this.address='',this.city='',this.country='IN',this.timeZone='Asia/Kolkata'});
  final String id,orgId; String name,publication,description,address,city,country,timeZone; bool active;
}
class HFacility { HFacility(this.id,this.propertyId,this.code,this.name); final String id,propertyId,code,name; }
class HMedia { HMedia(this.id,this.propertyId,this.kind,this.uri,this.alt,this.order); final String id,propertyId,kind,uri,alt; final int order; }
class HPolicy { HPolicy(this.id,this.propertyId,this.kind,this.text,this.from); final String id,propertyId,kind,text; final DateTime from; }
class HType { HType(this.id,this.propertyId,this.name,this.occupancy,{this.active=true}); final String id,propertyId,name; final int occupancy; bool active; }
class HRoom { HRoom(this.id,this.propertyId,this.typeId,this.number,{this.status='Available'}); final String id,propertyId,typeId,number; String status; }
class HBlock { HBlock(this.id,this.roomId,this.start,this.end,this.reason); final String id,roomId,reason; final DateTime start,end; bool covers(DateTime day)=>!day.isBefore(start)&&day.isBefore(end); }
class HRate { HRate(this.id,this.propertyId,this.typeId,this.name,this.currency,{this.active=true}); final String id,propertyId,typeId,name,currency; bool active; }
class HNight { HNight(this.rateId,this.date,this.amount); final String rateId; final DateTime date; final double amount; }
class HInventory {
  HInventory(this.typeId,this.date,this.capacity,this.manual,this.maintenance,{this.reserved=0});
  final String typeId; final DateTime date; int capacity,manual,maintenance,reserved;
  int get available=>capacity-manual-maintenance-reserved;
}
class HGuest { HGuest(this.name,this.primary); final String name; final bool primary; }
class HPrice {
  HPrice(this.currency,this.quantity,List<HNight> nights,this.total):nights=List.unmodifiable(nights);
  final String currency; final int quantity; final List<HNight> nights; final double total;
}
class HHistory { HHistory(this.from,this.to,this.at,this.actor,this.reason); final String? from; final String to,actor,reason; final DateTime at; }
class HBooking {
  HBooking(this.id,this.customerId,this.propertyId,this.typeId,this.rateId,this.start,this.end,this.quantity,this.mode,this.price,List<HPolicy> policy,List<HGuest> guests,this.status,{this.expires})
      :policy=List.unmodifiable(policy),guests=List.unmodifiable(guests);
  final String id,customerId,propertyId,typeId,rateId,mode; final DateTime start,end; final int quantity; final HPrice price; final List<HPolicy> policy; final List<HGuest> guests; final DateTime? expires;
  String status; final List<HHistory> history=[]; final List<String> assigned=[]; DateTime? checkedIn,checkedOut,completed;
}
class HMember {
  HMember(this.id,this.userId,this.name,this.orgId,this.role,this.propertyIds,{this.active=true});
  final String id,userId,name,orgId,role; final Set<String> propertyIds; bool active;
}
class HFinance { HFinance(this.id,this.orgId,this.propertyId,this.stream,this.label,this.status,this.currency,this.amount); final String id,orgId,stream,label,status; final String? propertyId,currency; final double? amount; }
class HSnapshot {
  HSnapshot(this.properties,this.facilities,this.media,this.policies,this.types,this.rooms,this.blocks,this.rates,this.nights,this.inventory,this.bookings,this.members,this.finance);
  final List<HProperty> properties; final List<HFacility> facilities; final List<HMedia> media; final List<HPolicy> policies; final List<HType> types; final List<HRoom> rooms; final List<HBlock> blocks; final List<HRate> rates; final List<HNight> nights; final List<HInventory> inventory; final List<HBooking> bookings; final List<HMember> members; final List<HFinance> finance;
}
class HBookingInput {
  HBookingInput(this.customerId,this.propertyId,this.typeId,this.rateId,this.start,this.end,this.quantity,this.mode,this.guests,this.key);
  final String customerId,propertyId,typeId,rateId,mode,key; final DateTime start,end; final int quantity; final List<HGuest> guests;
}
String hId(){ final r=Random.secure(); final b=List<int>.generate(16,(_)=>r.nextInt(256)); b[6]=(b[6]&15)|64;b[8]=(b[8]&63)|128;final h=b.map((x)=>x.toRadixString(16).padLeft(2,'0')).join();return '${h.substring(0,8)}-${h.substring(8,12)}-${h.substring(12,16)}-${h.substring(16,20)}-${h.substring(20)}'; }
DateTime hDay(DateTime d)=>DateTime.utc(d.year,d.month,d.day);
bool hOverlap(DateTime a,DateTime b,DateTime c,DateTime d)=>a.isBefore(d)&&c.isBefore(b);
