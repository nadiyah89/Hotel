# SharannOS V1

Independent foundation for the staff Flutter Web app, customer Flutter mobile app, and ASP.NET Core 10 API. The original `../visuals` files are source references and are unchanged.

The Flutter apps still contain static sample UI. The backend has tenancy/RBAC, catalog, inventory, booking/stay, separate financial records and staff Identity/JWT foundations. An optional local operator console provisions the initial Super Admin without a public registration route; MFA is mandatory for that account. No accounts are seeded. Customer authentication remains closed. Booking creation also requires configured tax/charge quoting and hold duration. There is no payment processing, SQL Server connection, or migration yet. The customer sample never takes a real payment.

## Build

```powershell
dotnet build backend/SharannOS.V1.sln
cd apps/staff_web; flutter pub get; flutter analyze; flutter build web
cd ../customer_mobile; flutter pub get; flutter analyze; flutter build web
```

The customer app also has an Android target: run `flutter build apk --debug`. Web is included as a local preview/build target; the customer product remains mobile-first. Flutter Doctor currently reports some unaccepted Android SDK licenses, although the debug APK builds successfully.

SDKs used: .NET 10.0.400, Flutter 3.35.4, Dart 3.9.2. Brand colour values in the shells are provisional visual estimates, not approved exact specifications.

Configuration placeholders are in `backend/SharannOS.Api/appsettings.Example.json`. Keep credentials in environment variables or a secrets manager when integrations are added.

In Development, `dotnet run --project backend/SharannOS.Api --launch-profile http` opens Swagger UI at `http://localhost:5086/swagger`. Set `Swagger__OpenBrowser=false` to suppress the automatic browser tab. Swagger is disabled outside Development.
