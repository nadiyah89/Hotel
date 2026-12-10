# SharannOS V1

Independent ASP.NET Core 10 API, Flutter Web staff dashboard, and Flutter customer mobile app. The original `../visuals` files are source references and are unchanged.

The backend implements tenancy/RBAC, property catalog, room-type inventory, booking/stay foundations, separate financial records, staff Identity/JWT, mandatory Super Admin MFA, and Firebase customer ID-token verification. An operator-only local console provisions the initial Super Admin; there is no public staff registration or seeded account. Firebase Phone test-mode code and the customer session endpoint exist, but **Task 3D end-to-end verification remains pending on the office laptop**. No production SMS is configured.

## Applications

- **Phase 4 Super Admin dashboard:** seven interactive areas for command center, organizations, properties, reservations, finance, access/audit, and account. It opens with a clearly labelled simulated staff context and consistent sample records. Typed mock and API repositories are separate; live staff login/MFA transport and platform-wide list/aggregate endpoints are still needed before API mode can run the complete dashboard.
- **Phase 5 hotel workspace:** OrganizationAdmin, HotelManager, FrontDesk, and Accounts sample workspaces share the staff Web app. Navigation and local interactions respect mock membership, permission, organization, and property scope. The typed API adapter maps supported backend routes, but its aggregate load is disabled because required list endpoints and authenticated browser transport are missing. See [staff Web README](apps/staff_web/README.md).
- **Phase 6 customer app:** Android customer journey with discovery, property/room details, dates, booking review, sample bookings/history, cancellation, profile, and logout. The default build uses clearly labelled SAMPLE DATA and a simulated local account. A separate Firebase test-mode repository obtains an ID token for the backend customer session; public property discovery and quote endpoints are missing, so listings remain labelled samples and booking submission is disabled. See [customer app README](apps/customer_mobile/README.md).

All mock actions are local previews. They do not create real bookings, capture payments, submit refunds, or settle fees.

## Build

```powershell
dotnet build backend/SharannOS.V1.sln
cd apps/staff_web; flutter pub get; flutter analyze; flutter build web
cd ../customer_mobile; flutter pub get; flutter analyze; flutter build web
```

The customer app also has an Android target: run `flutter build apk --debug`. Web is included as a preview/build target; the customer product remains mobile-first. Flutter Doctor reports some unaccepted Android SDK licenses, although the debug APK built on the development laptop.

SDKs used: .NET 10.0.400, Flutter 3.35.4, Dart 3.9.2. Brand colour values are provisional visual estimates, not approved exact specifications.

Configuration placeholders are in `backend/SharannOS.Api/appsettings.Example.json`. Keep credentials in environment variables or a secrets manager when integrations are added.

In Development, `dotnet run --project backend/SharannOS.Api --launch-profile http` opens Swagger UI at `http://localhost:5086/swagger`. Set `Swagger__OpenBrowser=false` to suppress the automatic browser tab. Swagger is disabled outside Development.

## Deployment status

**This V1 backend is not production-ready.** Identity, MFA, sessions, customer profiles, inventory, bookings, finance, and audit records use process-local stores and disappear on restart. SQL Server persistence and migrations are not implemented. The staff dashboards have no live authenticated login/session integration. Booking creation is blocked by unconfigured quote/tax and hold policies; payment capture, refund submission, and settlement are disabled. Task 3D Firebase test-phone end-to-end verification remains pending on the office laptop. See [backend README](backend/README.md) for configuration and security boundaries.
