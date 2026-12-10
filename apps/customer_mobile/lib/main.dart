import 'package:flutter/material.dart';
import 'customer_auth.dart';
import 'customer_journey.dart';
import 'mock_customer_repositories.dart';
import 'api_customer_repositories.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  try {
    await initializeCustomerFirebase();
    runApp(
      CustomerJourneyApp(
        repositories: firebaseTestMode
            ? createFirebaseCustomerRepositories()
            : createMockCustomerRepositories(),
      ),
    );
  } catch (error) {
    runApp(
      MaterialApp(
        home: Scaffold(
          body: Center(
            child: Text(
              'Firebase test configuration error: $error',
              textAlign: TextAlign.center,
            ),
          ),
        ),
      ),
    );
  }
}

/// Provisional visual values pending approved brand tokens.
class Brand {
  static const burgundy = Color(0xFF5B0D20);
  static const gold = Color(0xFFAE8952);
  static const canvas = Color(0xFFFAF8F4);
  static const blush = Color(0xFFF4EBE8);
}

class CustomerApp extends StatelessWidget {
  const CustomerApp({super.key});

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'SharannOS V1',
    debugShowCheckedModeBanner: false,
    theme: ThemeData(
      useMaterial3: true,
      colorScheme: ColorScheme.fromSeed(
        seedColor: Brand.burgundy,
        surface: Brand.canvas,
      ),
      scaffoldBackgroundColor: Brand.canvas,
    ),
    home: const CustomerShell(),
  );
}

class CustomerShell extends StatefulWidget {
  const CustomerShell({super.key});

  @override
  State<CustomerShell> createState() => _CustomerShellState();
}

class _CustomerShellState extends State<CustomerShell> {
  int selected = 0;
  final phone = TextEditingController();
  final otp = TextEditingController();
  FirebaseTestCustomerAuth? auth;
  CustomerSession? session;
  bool busy = false;
  bool codeSent = false;
  String? authError;

  @override
  void initState() {
    super.initState();
    if (firebaseTestMode) {
      auth = FirebaseTestCustomerAuth();
      restoreSession();
    }
  }

  @override
  void dispose() {
    phone.dispose();
    otp.dispose();
    super.dispose();
  }

  Future<void> restoreSession() async {
    setState(() {
      busy = true;
      authError = null;
    });
    try {
      final restored = await auth!.restore();
      if (mounted) setState(() => session = restored);
    } catch (error) {
      if (mounted) setState(() => authError = error.toString());
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> sendCode() async {
    if (!RegExp(r'^\+[1-9]\d{6,14}$').hasMatch(phone.text.trim())) {
      setState(
        () => authError = 'Enter a phone number in +countrycode format.',
      );
      return;
    }
    setState(() {
      busy = true;
      authError = null;
    });
    try {
      await auth!.sendCode(
        phone.text.trim(),
        onCodeSent: () {
          if (mounted) {
            setState(() {
              codeSent = true;
              busy = false;
            });
          }
        },
        onError: (message) {
          if (mounted) {
            setState(() {
              authError = message;
              busy = false;
            });
          }
        },
        onAutoVerified: restoreSession,
      );
    } catch (error) {
      if (mounted) {
        setState(() {
          authError = error.toString();
          busy = false;
        });
      }
    }
  }

  Future<void> verifyCode() async {
    setState(() {
      busy = true;
      authError = null;
    });
    try {
      final verified = await auth!.verifyCode(otp.text.trim());
      if (mounted) setState(() => session = verified);
    } catch (error) {
      if (mounted) setState(() => authError = error.toString());
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> logout() async {
    setState(() => busy = true);
    try {
      await auth!.logout();
      if (mounted) {
        setState(() {
          session = null;
          codeSent = false;
          otp.clear();
        });
      }
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  void sampleNotice() => ScaffoldMessenger.of(context).showSnackBar(
    const SnackBar(
      content: Text('Sample preview only. Booking is not connected.'),
    ),
  );

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      backgroundColor: Brand.blush,
      toolbarHeight: 88,
      titleSpacing: 16,
      title: Row(
        children: [
          Image.asset(
            'assets/brand/sharannos-logo-transparent.png',
            width: 66,
            height: 60,
            fit: BoxFit.contain,
            semanticLabel: 'SharannOS',
          ),
          const SizedBox(width: 8),
          const Flexible(
            child: Text(
              'SharannOS',
              style: TextStyle(
                fontFamily: 'serif',
                fontSize: 27,
                color: Brand.burgundy,
              ),
            ),
          ),
        ],
      ),
      actions: [
        Padding(
          padding: EdgeInsets.only(right: 12),
          child: Center(
            child: Chip(
              label: Text(
                firebaseTestMode ? 'FIREBASE TEST' : 'SIMULATED PREVIEW',
              ),
            ),
          ),
        ),
      ],
    ),
    body: selected == 0 || selected == 1 ? discovery() : accountPage(),
    bottomNavigationBar: NavigationBar(
      selectedIndex: selected,
      onDestinationSelected: (value) => setState(() => selected = value),
      destinations: const [
        NavigationDestination(icon: Icon(Icons.home_outlined), label: 'Home'),
        NavigationDestination(
          icon: Icon(Icons.explore_outlined),
          label: 'Explore',
        ),
        NavigationDestination(
          icon: Icon(Icons.luggage_outlined),
          label: 'Bookings',
        ),
        NavigationDestination(
          icon: Icon(Icons.person_outline),
          label: 'Profile',
        ),
      ],
    ),
  );

  Widget accountPage() => ListView(
    padding: const EdgeInsets.all(24),
    children: [
      Text(
        selected == 2 ? 'Your bookings' : 'Your profile',
        style: const TextStyle(fontSize: 26, fontFamily: 'serif'),
      ),
      const SizedBox(height: 16),
      if (busy) const LinearProgressIndicator(),
      if (authError != null)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 12),
          child: Text(authError!, style: const TextStyle(color: Colors.red)),
        ),
      if (authError != null && firebaseTestMode && session == null)
        OutlinedButton(
          onPressed: busy ? null : restoreSession,
          child: const Text('Retry session restoration'),
        ),
      if (!firebaseTestMode)
        const Card(
          child: Padding(
            padding: EdgeInsets.all(16),
            child: Text(
              'SIMULATED PREVIEW ONLY. Firebase sign-in is disabled; no customer identity or API session is created.',
            ),
          ),
        )
      else if (session != null) ...[
        Text('Verified Firebase customer: ${session!.phoneNumber}'),
        const SizedBox(height: 8),
        Text(
          session!.displayName.isEmpty
              ? 'Profile name not set'
              : session!.displayName,
        ),
        if (selected == 2)
          const Padding(
            padding: EdgeInsets.only(top: 20),
            child: Text('Bookings will appear here after API integration.'),
          ),
        const SizedBox(height: 20),
        OutlinedButton(
          onPressed: busy ? null : logout,
          child: const Text('Log out'),
        ),
      ] else ...[
        const Text(
          'Use a phone number and fixed OTP configured in your Firebase test project.',
        ),
        const SizedBox(height: 16),
        TextField(
          controller: phone,
          keyboardType: TextInputType.phone,
          decoration: const InputDecoration(
            labelText: 'Test phone number (+countrycode...)',
          ),
        ),
        const SizedBox(height: 12),
        FilledButton(
          onPressed: busy ? null : sendCode,
          child: const Text('Request test OTP'),
        ),
        if (codeSent) ...[
          const SizedBox(height: 16),
          TextField(
            controller: otp,
            keyboardType: TextInputType.number,
            decoration: const InputDecoration(
              labelText: 'OTP from Firebase test configuration',
            ),
          ),
          const SizedBox(height: 12),
          FilledButton(
            onPressed: busy ? null : verifyCode,
            child: const Text('Verify and sign in'),
          ),
        ],
      ],
    ],
  );

  Widget discovery() => ListView(
    padding: const EdgeInsets.fromLTRB(20, 24, 20, 32),
    children: [
      FilledButton.icon(
        onPressed: sampleNotice,
        icon: const Icon(Icons.search),
        label: const Text('Find your stay'),
        style: FilledButton.styleFrom(
          backgroundColor: Brand.burgundy,
          minimumSize: const Size.fromHeight(64),
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(20),
          ),
        ),
      ),
      const SizedBox(height: 16),
      const Text(
        'Foundation preview · sample destinations',
        style: TextStyle(fontSize: 12, color: Colors.black54),
      ),
      const SizedBox(height: 34),
      const Text(
        'A place for every mood',
        style: TextStyle(fontFamily: 'serif', fontSize: 28),
      ),
      const SizedBox(height: 16),
      SizedBox(
        height: 138,
        child: ListView(
          scrollDirection: Axis.horizontal,
          children: const [
            Destination(
              name: 'Jaipur',
              icon: Icons.wb_sunny_outlined,
              tint: Color(0xFFEAD3AD),
            ),
            Destination(
              name: 'Goa',
              icon: Icons.beach_access_outlined,
              tint: Color(0xFFBEDDD4),
            ),
            Destination(
              name: 'Manali',
              icon: Icons.landscape_outlined,
              tint: Color(0xFFC2D2D3),
            ),
          ],
        ),
      ),
      const SizedBox(height: 36),
      const Text(
        'Stays worth discovering',
        style: TextStyle(fontFamily: 'serif', fontSize: 27),
      ),
      const SizedBox(height: 16),
      Card(
        clipBehavior: Clip.antiAlias,
        color: Colors.white,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              height: 184,
              width: double.infinity,
              color: const Color(0xFFE5CFAD),
              child: const Center(
                child: Icon(
                  Icons.hotel_outlined,
                  size: 72,
                  color: Brand.burgundy,
                ),
              ),
            ),
            const Padding(
              padding: EdgeInsets.all(18),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    'SAMPLE PROPERTY',
                    style: TextStyle(letterSpacing: 1.2, fontSize: 11),
                  ),
                  SizedBox(height: 6),
                  Text(
                    'The Saffron Courtyard',
                    style: TextStyle(fontFamily: 'serif', fontSize: 25),
                  ),
                  SizedBox(height: 6),
                  Text('Jaipur · Preview listing'),
                ],
              ),
            ),
          ],
        ),
      ),
    ],
  );
}

class Destination extends StatelessWidget {
  const Destination({
    super.key,
    required this.name,
    required this.icon,
    required this.tint,
  });
  final String name;
  final IconData icon;
  final Color tint;

  @override
  Widget build(BuildContext context) => Container(
    width: 120,
    margin: const EdgeInsets.only(right: 12),
    decoration: BoxDecoration(
      color: Colors.white,
      borderRadius: BorderRadius.circular(18),
    ),
    child: Column(
      children: [
        Expanded(
          child: Container(
            width: double.infinity,
            decoration: BoxDecoration(
              color: tint,
              borderRadius: const BorderRadius.vertical(
                top: Radius.circular(18),
              ),
            ),
            child: Icon(icon, size: 50, color: Brand.burgundy),
          ),
        ),
        Padding(
          padding: const EdgeInsets.all(12),
          child: Text(
            name,
            style: const TextStyle(fontWeight: FontWeight.w600),
          ),
        ),
      ],
    ),
  );
}
