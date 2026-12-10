# SharannOS V1 staff web

Seven-area Super Admin dashboard preview. Run `flutter analyze`, `flutter test test/dashboard_test.dart`, `flutter build web`, or `flutter run -d chrome` in this folder.

The app starts in **SAMPLE DATA** mode. Entering the dashboard creates only an in-memory simulated staff context. The repository interface in `lib/dashboard_data.dart` is the screen boundary; `MockDashboardRepository` provides coherent examples. `ApiDashboardRepository` in `lib/api_dashboard_repository.dart` maps supported operations to existing endpoint paths through an injected authenticated transport. API mode is deliberately not enabled until staff login/MFA transport and missing list endpoints are available. Backend authorization remains authoritative.

Supported backend operations represented in sample interactions: organization creation; property submit, approve and publish; membership deactivation and property assignment; unpriced subscription-plan drafting. Sample actions change local data only. The API adapter disables plan drafting until a stable idempotency key is supplied. No financial capture, refund submission, settlement or payment simulation exists.

Current API gaps for a live platform dashboard: organization/property/membership platform-wide lists, platform summary and exception aggregates, cross-property reservation register, and a unified platform finance register. Existing property-scoped catalog, availability, booking history, customer payment, subscription, booking-fee, ledger, reconciliation and audit reads can be integrated once a scoped reader and authenticated transport are supplied. Property catalog, inventory and nightly rates, plus booking history, use contract-shaped sample records. The sample deliberately omits booking price and policy snapshots; live values must come from immutable backend snapshots. Full staff sign-in, MFA and browser refresh-session handling remain a separate frontend integration task.

The palette is a visual estimate from the approved desktop screenshots. The logo is a copied runtime asset; source references under `D:\SharannOS\visuals` remain untouched.
