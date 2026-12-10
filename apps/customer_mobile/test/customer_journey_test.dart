import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:customer_mobile/api_customer_repositories.dart';
import 'package:customer_mobile/customer_journey.dart';
import 'package:customer_mobile/customer_models.dart';
import 'package:customer_mobile/mock_customer_repositories.dart';

void main() {
  test(
    'mock auth is explicit simulation and restores only local session',
    () async {
      final auth = MockCustomerAuthRepository();
      expect(await auth.restore(), isNull);
      await expectLater(
        auth.requestCode(
          '+10000000000',
          onSent: () {},
          onError: (_) {},
          onAutoVerified: () {},
        ),
        throwsStateError,
      );
      final user = await auth.enterSample();
      expect(user.simulated, isTrue);
      expect(await auth.freshIdToken(), isNull);
      expect((await auth.restore())?.id, user.id);
      await auth.logout();
      expect(await auth.restore(), isNull);
    },
  );
  test('sample discovery, details, availability and date validation', () async {
    final repo = MockCustomerDiscoveryRepository();
    final found = await repo.discover(query: 'Jaipur');
    expect(found.length, 1);
    final p = await repo.property(found.first.id);
    expect(p.facilities, isNotEmpty);
    expect(p.policies.any((x) => x.kind == 'Cancellation'), isTrue);
    final start = customerDay(
      DateTime.now().toUtc(),
    ).add(const Duration(days: 2));
    final available = await repo.availability(
      p.roomTypes.first.id,
      start,
      start.add(const Duration(days: 2)),
    );
    expect(available.nights.length, 2);
    expect(available.availableRooms, 2);
    expect(
      (await repo.nightlyBaseRate(
        p.roomTypes.first.ratePlanId,
        start,
      ))?.baseAmount,
      4800,
    );
    await expectLater(
      repo.availability(p.roomTypes.first.id, start, start),
      throwsArgumentError,
    );
  });
  test(
    'booking snapshots, ownership, cancellation and blocked creation',
    () async {
      final repos = createMockCustomerRepositories();
      final auth = repos.auth as MockCustomerAuthRepository;
      await auth.enterSample();
      final bookings = await repos.bookings.myBookings();
      expect(bookings.length, 2);
      final confirmed = bookings.first;
      expect(confirmed.price.grandTotal, 9600);
      expect(confirmed.price.nightly.length, 2);
      expect(
        confirmed.policy.policies.any((x) => x.kind == 'Cancellation'),
        isTrue,
      );
      final cancelled = await repos.bookings.cancel(confirmed.id);
      expect(cancelled.status, 'Cancelled');
      await expectLater(repos.bookings.cancel(confirmed.id), throwsStateError);
      await expectLater(
        repos.bookings.create(
          CustomerBookingDraft(
            confirmed.propertyId,
            confirmed.roomTypeId,
            confirmed.ratePlanId,
            confirmed.checkIn,
            confirmed.checkOut,
            1,
            'PayAtHotel',
            confirmed.guests,
            'key',
          ),
        ),
        throwsStateError,
      );
      auth.setIdentity(
        const CustomerIdentity(
          'ffffffff-ffff-4fff-8fff-ffffffffffff',
          '',
          'Other',
          'Active',
          simulated: true,
        ),
      );
      await expectLater(repos.bookings.booking(confirmed.id), throwsStateError);
    },
  );
  test(
    'API adapter maps only existing anonymous availability; blocked endpoints fail honestly',
    () async {
      final auth = MockCustomerAuthRepository();
      final client = MockClient((request) async {
        expect(
          request.url.path,
          '/api/v1/discovery/room-types/${SampleCustomerIds.king}/availability',
        );
        return http.Response(
          jsonEncode({
            'roomTypeId': SampleCustomerIds.king,
            'checkIn': '2026-12-12',
            'checkOut': '2026-12-13',
            'availableRooms': 2,
            'nights': [
              {
                'date': '2026-12-12',
                'sellable': 3,
                'reserved': 1,
                'available': 2,
              },
            ],
          }),
          200,
        );
      });
      final api = ApiCustomerRepository(
        auth,
        client: client,
        baseUrl: 'https://example.test',
      );
      final result = await api.availability(
        SampleCustomerIds.king,
        DateTime.utc(2026, 12, 12),
        DateTime.utc(2026, 12, 13),
      );
      expect(result.availableRooms, 2);
      await expectLater(api.discover(), throwsUnsupportedError);
      await expectLater(
        api.create(
          CustomerBookingDraft(
            SampleCustomerIds.courtyard,
            SampleCustomerIds.king,
            SampleCustomerIds.kingPlan,
            DateTime.utc(2026, 12, 12),
            DateTime.utc(2026, 12, 13),
            1,
            'Online',
            const [CustomerBookingGuest('Guest', true)],
            'key',
          ),
        ),
        throwsUnsupportedError,
      );
      await expectLater(api.profile(), throwsA(isA<CustomerSessionExpired>()));
    },
  );
  testWidgets(
    'phone-sized sample journey, price snapshot, cancellation and logout',
    (tester) async {
      tester.view.physicalSize = const Size(390, 844);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      final repositories = createMockCustomerRepositories();
      await tester.pumpWidget(CustomerJourneyApp(repositories: repositories));
      await tester.pumpAndSettle();
      expect(find.textContaining('SAMPLE DATA'), findsWidgets);
      await tester.tap(find.text('Explore'));
      await tester.pumpAndSettle();
      expect(find.text('The Saffron Courtyard'), findsOneWidget);
      await tester.tap(find.text('The Saffron Courtyard'));
      await tester.pumpAndSettle();
      expect(find.text('Facilities'), findsOneWidget);
      await tester.scrollUntilVisible(find.text('View room types'), 200);
      await tester.tap(find.text('View room types'));
      await tester.pumpAndSettle();
      expect(find.text('Courtyard King'), findsOneWidget);
      await tester.tap(find.byIcon(Icons.arrow_back));
      await tester.pumpAndSettle();
      await tester.tap(find.byIcon(Icons.arrow_back));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Account'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Phone sign in'));
      await tester.pumpAndSettle();
      expect(find.text('Request Firebase test OTP'), findsOneWidget);
      await tester.tap(find.text('Enter SAMPLE ACCOUNT'));
      await tester.pump(const Duration(seconds: 5));
      await tester.pumpAndSettle();
      await tester.tap(find.text('My Bookings'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('View booking').first);
      await tester.pumpAndSettle();
      expect(find.textContaining('Grand total:'), findsOneWidget);
      await tester.pump(const Duration(seconds: 6));
      await tester.pumpAndSettle();
      await tester.scrollUntilVisible(find.text('Cancel sample booking'), 300);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Cancel sample booking'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Cancel').last);
      await tester.pumpAndSettle();
      expect(
        (await repositories.bookings.myBookings()).first.status,
        'Cancelled',
      );
      await tester.tap(find.byIcon(Icons.arrow_back));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Account'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Log out'));
      await tester.pumpAndSettle();
      expect(await repositories.auth.restore(), isNull);
      await tester.tap(find.text('Account'));
      await tester.pumpAndSettle();
      expect(find.text('Phone sign in'), findsOneWidget);
      expect(tester.takeException(), isNull);
    },
  );
}
