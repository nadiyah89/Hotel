import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:staff_web/hotel/contracts.dart';
import 'package:staff_web/hotel/hotel_app.dart';
import 'package:staff_web/hotel/mock_repository.dart';

void main(){
  test('four-role scope and navigation permissions',() async {
    for(final role in ['OrganizationAdmin','HotelManager','FrontDesk','Accounts']){
      final repo=MockHotelRepository(role);final session=await repo.enterSample();final data=await repo.load();
      expect(data.properties.every((p)=>p.orgId==HId.org1),isTrue);
      expect(data.properties.length,role=='OrganizationAdmin'?2:1);
      expect(session.can(HP.staff),role=='OrganizationAdmin');
      expect(session.can(HP.bookingRead),role!='Accounts');
      expect(session.can(HP.paymentRead),role!='FrontDesk');
      expect(session.can(HP.inventoryEdit),role=='OrganizationAdmin'||role=='HotelManager');
      await expectLater(repo.saveDetails(HId.p3,description:'x',address:'x',city:'x',country:'IN',timeZone:'Asia/Kolkata'),throwsStateError);
      if(role!='OrganizationAdmin')await expectLater(repo.saveDetails(HId.p2,description:'x',address:'x',city:'x',country:'IN',timeZone:'Asia/Kolkata'),throwsStateError);
    }
  });
  test('inventory and assignment enforce capacity and overlap',() async {
    final repo=MockHotelRepository('HotelManager');await repo.enterSample();
    await expectLater(repo.configureInventory(HId.t1,repo.date(2),2,1),throwsStateError);
    await expectLater(repo.addRoom(HId.t1,'101'),throwsStateError);
    await repo.addMaintenance(repo.rooms.first.id,repo.date(2),repo.date(3),'Sample repair');
    await expectLater(repo.addMaintenance(repo.rooms[1].id,repo.date(2),repo.date(3),'Second repair'),throwsStateError);
    final a=repo.bookings.first,b=repo.bookings[1],room=repo.rooms[1];
    await repo.assignRoom(a.id,room.id);
    await expectLater(repo.assignRoom(b.id,room.id),throwsStateError);
    await repo.bookingAction(a.id,'CheckIn');
    await repo.bookingAction(a.id,'CheckOut');
    await repo.bookingAction(a.id,'Complete');
    await expectLater(repo.bookingAction(a.id,'CheckIn'),throwsStateError);
  });
  test('booking transitions keep online pending and release cancelled inventory',() async {
    final repo=MockHotelRepository('FrontDesk');await repo.enterSample();
    final online=repo.bookings[2];
    await repo.bookingAction(online.id,'StartOnline');expect(online.status,'PendingOnlinePayment');
    await expectLater(repo.bookingAction(online.id,'ConfirmPayAtHotel'),throwsStateError);
    final before=repo.inventory.firstWhere((d)=>d.typeId==HId.t2&&d.date==repo.date(2)).reserved;
    await expectLater(repo.bookingAction(online.id,'Cancel'),throwsStateError); // FrontDesk lacks cancellation permission.
    final manager=MockHotelRepository('HotelManager');await manager.enterSample();
    final held=manager.bookings[3];final day=manager.inventory.firstWhere((d)=>d.typeId==HId.t1&&d.date==manager.date(5));
    final quantity=day.reserved;await manager.bookingAction(held.id,'ConfirmPayAtHotel');expect(day.reserved,quantity);
    await manager.bookingAction(held.id,'Cancel');expect(day.reserved,quantity-1);
    expect(held.price.total,9600);expect(held.policy.where((p)=>p.kind=='Cancellation'),isNotEmpty);
    expect(before,1);
    await expectLater(manager.createBooking(HBookingInput(HId.customer,HId.p1,HId.t1,HId.r1,manager.date(2),manager.date(4),1,'PayAtHotel',[HGuest('Guest',true)],'key')),throwsStateError);
  });
  test('Accounts sees only pending online payment for a known scoped booking',() async {
    final repo=MockHotelRepository('Accounts');await repo.enterSample();
    final payment=await repo.paymentForBooking('c0000005-0000-4000-8000-000000000005');
    expect(payment.status,'Pending');expect(payment.stream,'CustomerRoomPayment');
    expect((await repo.load()).bookings,isEmpty);
    await expectLater(repo.paymentForBooking('c0000001-0000-4000-8000-000000000001'),throwsStateError);
    await expectLater(repo.financialForProperty(HId.p3),throwsStateError);
  });
  test('inactive membership and assignment are rejected on every mock access',() async {
    final repo=MockHotelRepository('HotelManager');final session=await repo.enterSample();
    session.propertyIds.remove(HId.p1);
    await expectLater(repo.availability(HId.t1,repo.date(2),repo.date(3)),throwsStateError);
    session.propertyIds.add(HId.p1);
    repo.members.firstWhere((m)=>m.id==session.membershipId).active=false;
    await expectLater(repo.load(),throwsStateError);
  });
  testWidgets('role-specific sidebar, property context and sample indicator',(tester) async {
    tester.view.physicalSize=const Size(1350,900);tester.view.devicePixelRatio=1;
    addTearDown(tester.view.resetPhysicalSize);addTearDown(tester.view.resetDevicePixelRatio);
    for(final role in ['OrganizationAdmin','HotelManager','FrontDesk','Accounts']){
      await tester.pumpWidget(HotelApp(key:ValueKey(role),previewRole:role));await tester.pumpAndSettle();
      await tester.tap(find.text('Open sample hotel workspace'));await tester.pumpAndSettle();
      expect(find.text('SAMPLE DATA'),findsWidgets);
      expect(find.text('Staff'),role=='OrganizationAdmin'?findsOneWidget:findsNothing);
      expect(find.text('Finance'),role=='FrontDesk'?findsNothing:findsOneWidget);
      expect(find.text('Reservations'),role=='Accounts'?findsNothing:findsOneWidget);
      expect(find.byKey(const Key('property-context')),findsOneWidget);
    }
  });
  testWidgets('compact layout exposes hotel drawer',(tester) async {
    tester.view.physicalSize=const Size(640,820);tester.view.devicePixelRatio=1;
    addTearDown(tester.view.resetPhysicalSize);addTearDown(tester.view.resetDevicePixelRatio);
    await tester.pumpWidget(const HotelApp(previewRole:'FrontDesk'));await tester.pumpAndSettle();
    await tester.tap(find.text('Open sample hotel workspace'));await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Open navigation menu'));await tester.pumpAndSettle();
    expect(find.text('Reservations'),findsOneWidget);expect(find.text('Finance'),findsNothing);
  });
}
