# Customer mobile shell

Independent mobile-first Flutter discovery foundation. Destinations and listing are static samples, and booking is unavailable. The web target supports local preview; Android is the mobile target.

Run `flutter pub get`, `flutter analyze`, and `flutter build web` in this folder. `flutter build apk --debug` produces the Android artifact on the current laptop; Flutter Doctor still reports some unaccepted Android SDK licenses. For a manual browser preview, run `flutter run -d chrome`.

Default builds show a **simulated preview** and cannot create an authenticated session. To use a Firebase test project on Android, configure its test phone numbers and fixed OTPs in Firebase Console, register the Android app and signing SHA fingerprints, then supply public project settings at build time: `--dart-define=FIREBASE_TEST_MODE=true`, `FIREBASE_PROJECT_ID`, `FIREBASE_API_KEY`, `FIREBASE_APP_ID`, `FIREBASE_SENDER_ID`, and `API_BASE_URL`. The app sends the Firebase ID token to `POST /api/v1/customer/session`; the backend independently verifies it. No OTP, test phone number, or service-account credential is embedded in the app. Production SMS setup is deferred.
