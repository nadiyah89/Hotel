# SharannOS customer app

Independent Android customer journey. The default build is an explicitly labelled **SAMPLE DATA** preview: simulated local account, sample properties, sample availability, and sample booking records. It makes no real booking or payment. Booking submission is disabled because the backend has no public property catalogue, public quote, configured tax/price policy, or inventory hold policy.

## Repository boundaries

`CustomerRepositories` exposes typed auth, discovery, booking and profile interfaces. `mock_customer_repositories.dart` supplies consistent local samples. `api_customer_repositories.dart` uses only existing V1 routes: `POST /api/v1/customer/session`, `GET/PATCH /api/v1/customer/me`, customer booking list, detail, history and cancel, and anonymous `GET /api/v1/discovery/room-types/{id}/availability`. The app does not call booking POST while backend quote and hold policies are unconfigured. In Firebase test mode, discovery remains visibly labelled sample content. No public property list, details, room catalogue, or quote route exists yet.

## Local checks

```powershell
cd D:\SharannOS\SharannOS.V1\apps\customer_mobile
flutter analyze
flutter test test/customer_journey_test.dart
flutter build apk --debug
flutter build web
```

## Firebase test mode

In Firebase Console, register Android application ID `com.example.customer_mobile`, set the debug signing SHA fingerprints, enable Phone Authentication, and add test phone numbers with fixed OTPs. These numbers and codes remain in Firebase Console. Supply only public Flutter values at build time: `FIREBASE_TEST_MODE=true`, `FIREBASE_PROJECT_ID`, `FIREBASE_API_KEY`, `FIREBASE_APP_ID`, `FIREBASE_SENDER_ID`, `FIREBASE_TEST_PHONES` (comma-separated allowlist matching Console test numbers), and an HTTPS `API_BASE_URL` reachable by the phone. The app rejects numbers outside the allowlist, obtains a Firebase ID token and posts it to the customer-session endpoint. The backend must independently verify that token with its own secure Firebase Admin test-project configuration. No service-account secret belongs in Flutter or source control. Default builds do not initiate SMS.

## OnePlus Nord debug run

On the phone: Settings > About device > Version > tap Build number seven times; then Settings > System settings > Developer options > enable USB debugging. Connect by data-capable USB cable, choose File transfer, and approve the computer's RSA fingerprint prompt. In PowerShell:

```powershell
& 'C:\Users\knadi\AppData\Local\Android\Sdk\platform-tools\adb.exe' devices
flutter devices
flutter build apk --debug
& 'C:\Users\knadi\AppData\Local\Android\Sdk\platform-tools\adb.exe' install -r build/app/outputs/flutter-apk/app-debug.apk
& 'C:\Users\knadi\AppData\Local\Android\Sdk\platform-tools\adb.exe' shell am start -n com.example.customer_mobile/.MainActivity
```

For a local backend, `adb reverse tcp:<port> tcp:<port>` only forwards a port; it does not fix HTTPS trust. Use a certificate the phone trusts, and do not disable certificate validation. In default sample mode, inspect discovery, property and room details, stay date selection, booking review (submission unavailable), simulated account, sample booking history, cancellation, profile edit and logout. Firebase end-to-end sign-in requires the Console and backend test-project setup above.
