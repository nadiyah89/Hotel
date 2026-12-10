import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:staff_web/dashboard_app.dart';
import 'package:staff_web/dashboard_data.dart';

class RestrictedRepository extends MockDashboardRepository {
  @override
  Future<StaffSession> signInDemo() async => const StaffSession(
    'Scoped Viewer', 'HotelManager', {StaffPermissions.propertyRead});
}

void main() {
  testWidgets('seven areas navigate and sample actions update locally', (tester) async {
    tester.view.physicalSize = const Size(1400, 900);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    await tester.pumpWidget(const DashboardApp());
    await tester.pumpAndSettle();
    await tester.tap(find.text('Open sample dashboard'));
    await tester.pumpAndSettle();
    expect(find.text('SAMPLE DATA'), findsWidgets);
    for (final title in ['Organizations', 'Properties', 'Reservations', 'Finance', 'Access & Audit', 'Account']) {
      await tester.tap(find.text(title).first);
      await tester.pumpAndSettle();
      expect(find.text(title), findsWidgets);
    }
    await tester.tap(find.text('Organizations').first);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Create organization'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField).last, 'Test Organization');
    await tester.tap(find.text('Save sample'));
    await tester.pumpAndSettle();
    expect(find.text('Test Organization'), findsOneWidget);
    await tester.tap(find.text('Properties').first);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Saffron River House'));
    await tester.pumpAndSettle();
    expect(find.text('Approve · sample'), findsOneWidget);
    await tester.ensureVisible(find.text('Approve · sample'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Approve · sample'));
    await tester.pumpAndSettle();
    expect(find.text('Publish · sample'), findsOneWidget);
    await tester.tap(find.text('Finance').first);
    await tester.pumpAndSettle();
    expect(find.text('Hotel booking fees'), findsOneWidget);
  });

  testWidgets('restricted permissions hide other areas; narrow layout uses drawer', (tester) async {
    tester.view.physicalSize = const Size(650, 850);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    await tester.pumpWidget(DashboardApp(repository: RestrictedRepository()));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Open sample dashboard'));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Open navigation menu'));
    await tester.pumpAndSettle();
    expect(find.text('Properties'), findsOneWidget);
    expect(find.text('Finance'), findsNothing);
    expect(find.text('Organizations'), findsNothing);
    expect(find.text('Account'), findsOneWidget);
  });
}
