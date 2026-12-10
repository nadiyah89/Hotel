import 'package:flutter/material.dart';
import 'dashboard_app.dart';
import 'hotel/hotel_app.dart';

void main() {
  const role = String.fromEnvironment('SHARANNOS_MOCK_ROLE', defaultValue: 'SharannOSSuperAdmin');
  if (const ['OrganizationAdmin', 'HotelManager', 'FrontDesk', 'Accounts'].contains(role)) {
    runApp(const HotelApp(previewRole: role));
  } else if (role == 'SharannOSSuperAdmin') {
    runApp(const DashboardApp());
  } else {
    throw ArgumentError('Unsupported sample workspace role');
  }
}

/// Provisional palette sampled by eye from the supplied references.
class Brand {
  static const burgundy = Color(0xFF5B0D20);
  static const gold = Color(0xFFAE8952);
  static const canvas = Color(0xFFF8F5F1);
  static const surface = Color(0xFFFFFFFF);
  static const muted = Color(0xFF756F6B);
}

class StaffApp extends StatelessWidget {
  const StaffApp({super.key});

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'SharannOS V1 Staff',
    debugShowCheckedModeBanner: false,
    theme: ThemeData(
      useMaterial3: true,
      colorScheme: ColorScheme.fromSeed(
        seedColor: Brand.burgundy,
        surface: Brand.canvas,
      ),
      scaffoldBackgroundColor: Brand.canvas,
    ),
    home: const StaffShell(),
  );
}

class StaffShell extends StatefulWidget {
  const StaffShell({super.key});

  @override
  State<StaffShell> createState() => _StaffShellState();
}

class _StaffShellState extends State<StaffShell> {
  int selected = 0;
  static const sections = [
    ('Command Center', Icons.dashboard_outlined),
    ('Reservations', Icons.calendar_today_outlined),
    ('Rooms & Live Status', Icons.bed_outlined),
    ('Accounts', Icons.receipt_long_outlined),
  ];

  Widget navigation(bool inDrawer) => Container(
    width: 232,
    color: Brand.surface,
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Padding(
          padding: const EdgeInsets.all(18),
          child: Image.asset(
            'assets/brand/sharannos-logo-transparent.png',
            height: 88,
            fit: BoxFit.contain,
            semanticLabel: 'SharannOS',
          ),
        ),
        const Padding(
          padding: EdgeInsets.fromLTRB(18, 8, 18, 14),
          child: Text(
            'STAFF WORKSPACE · SAMPLE',
            style: TextStyle(
              fontSize: 11,
              letterSpacing: 1.2,
              color: Brand.muted,
            ),
          ),
        ),
        for (var i = 0; i < sections.length; i++)
          ListTile(
            selected: selected == i,
            selectedTileColor: const Color(0xFFF3E9E0),
            selectedColor: Brand.burgundy,
            leading: Icon(sections[i].$2, size: 20),
            title: Text(sections[i].$1, style: const TextStyle(fontSize: 14)),
            onTap: () {
              setState(() => selected = i);
              if (inDrawer) Navigator.pop(context);
            },
          ),
        const Spacer(),
        const Padding(
          padding: EdgeInsets.all(18),
          child: Text(
            'Foundation preview · no staff sign-in',
            style: TextStyle(fontSize: 12, color: Brand.muted),
          ),
        ),
      ],
    ),
  );

  Widget content() => SingleChildScrollView(
    padding: const EdgeInsets.all(24),
    child: ConstrainedBox(
      constraints: const BoxConstraints(maxWidth: 1280),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            'Sample property · Foundation preview',
            style: TextStyle(color: Brand.muted),
          ),
          const SizedBox(height: 12),
          Text(
            sections[selected].$1,
            style: const TextStyle(
              fontFamily: 'serif',
              fontSize: 32,
              fontWeight: FontWeight.bold,
              color: Brand.burgundy,
            ),
          ),
          const SizedBox(height: 8),
          const Text(
            'Static sample content. Live hotel data and permissions are not connected.',
          ),
          const SizedBox(height: 24),
          if (selected == 0 || selected == 1) ...[
            Wrap(
              spacing: 12,
              runSpacing: 12,
              children: const [
                MetricCard(
                  label: 'ARRIVALS TODAY',
                  value: '0',
                  icon: Icons.login,
                ),
                MetricCard(
                  label: 'DEPARTURES TODAY',
                  value: '0',
                  icon: Icons.logout,
                ),
                MetricCard(label: 'IN-HOUSE', value: '0', icon: Icons.hotel),
                MetricCard(
                  label: 'ROOMS READY',
                  value: '0',
                  icon: Icons.check_circle_outline,
                ),
              ],
            ),
            const SizedBox(height: 24),
            Card(
              color: Brand.surface,
              child: Padding(
                padding: const EdgeInsets.all(20),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      'Reservations register',
                      style: TextStyle(
                        fontSize: 18,
                        fontWeight: FontWeight.w700,
                        color: Brand.burgundy,
                      ),
                    ),
                    const SizedBox(height: 8),
                    const Text(
                      'No reservations loaded in this foundation preview.',
                    ),
                    const SizedBox(height: 12),
                    SingleChildScrollView(
                      scrollDirection: Axis.horizontal,
                      child: DataTable(
                        columns: const [
                          DataColumn(label: Text('REFERENCE')),
                          DataColumn(label: Text('GUEST')),
                          DataColumn(label: Text('DATES')),
                          DataColumn(label: Text('STATUS')),
                        ],
                        rows: const [],
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ] else
            Card(
              color: Brand.surface,
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Text(
                  'The ${sections[selected].$1} workspace is ready for Task 2 features.',
                ),
              ),
            ),
        ],
      ),
    ),
  );

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, constraints) {
      final wide = constraints.maxWidth >= 800;
      final main = Scaffold(
        appBar: AppBar(
          title: const Text('SharannOS V1'),
          backgroundColor: Brand.surface,
          actions: const [
            Padding(
              padding: EdgeInsets.symmetric(horizontal: 16),
              child: Center(child: Chip(label: Text('SAMPLE DATA'))),
            ),
          ],
        ),
        drawer: wide ? null : Drawer(child: navigation(true)),
        body: content(),
      );
      return wide
          ? Row(
              children: [
                navigation(false),
                Expanded(child: main),
              ],
            )
          : main;
    },
  );
}

class MetricCard extends StatelessWidget {
  const MetricCard({
    super.key,
    required this.label,
    required this.value,
    required this.icon,
  });
  final String label;
  final String value;
  final IconData icon;

  @override
  Widget build(BuildContext context) => SizedBox(
    width: 210,
    child: Card(
      color: Brand.surface,
      child: Padding(
        padding: const EdgeInsets.all(18),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Text(
                  label,
                  style: const TextStyle(fontSize: 11, color: Brand.muted),
                ),
                Icon(icon, size: 18, color: Brand.gold),
              ],
            ),
            const SizedBox(height: 12),
            Text(
              value,
              style: const TextStyle(
                fontSize: 25,
                fontWeight: FontWeight.bold,
                color: Brand.burgundy,
              ),
            ),
          ],
        ),
      ),
    ),
  );
}
