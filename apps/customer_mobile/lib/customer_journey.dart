import 'package:flutter/material.dart';
import 'api_customer_repositories.dart';
import 'customer_models.dart';
import 'customer_repositories.dart';

abstract final class CustomerBrand {
  static const burgundy = Color(0xFF5B0D20),
      gold = Color(0xFFAE8952),
      cream = Color(0xFFFAF8F4),
      blush = Color(0xFFF4EBE8),
      muted = Color(0xFF756F6B);
}

class CustomerJourneyApp extends StatelessWidget {
  const CustomerJourneyApp({super.key, required this.repositories});
  final CustomerRepositories repositories;
  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'SharannOS V1',
    debugShowCheckedModeBanner: false,
    theme: ThemeData(
      useMaterial3: true,
      scaffoldBackgroundColor: CustomerBrand.cream,
      colorScheme: ColorScheme.fromSeed(seedColor: CustomerBrand.burgundy),
      cardTheme: CardThemeData(
        color: Colors.white,
        elevation: 0,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
      ),
      inputDecorationTheme: InputDecorationTheme(
        border: OutlineInputBorder(borderRadius: BorderRadius.circular(14)),
      ),
    ),
    home: CustomerJourney(repositories: repositories),
  );
}

class CustomerJourney extends StatefulWidget {
  const CustomerJourney({super.key, required this.repositories});
  final CustomerRepositories repositories;
  @override
  State<CustomerJourney> createState() => _CustomerJourneyState();
}

class _CustomerJourneyState extends State<CustomerJourney> {
  final phone = TextEditingController(),
      otp = TextEditingController(),
      search = TextEditingController(),
      guestName = TextEditingController();
  CustomerIdentity? identity;
  List<CustomerProperty> properties = [];
  List<CustomerBooking> bookings = [];
  CustomerProperty? selectedProperty;
  CustomerRoomType? selectedRoom;
  CustomerAvailability? availability;
  CustomerBooking? selectedBooking;
  List<CustomerBookingHistory> selectedHistory = [];
  DateTime? checkIn, checkOut;
  int rooms = 1, guests = 1;
  String paymentMode = 'PayAtHotel';
  String page = 'splash';
  bool busy = false, codeSent = false;
  String? error;
  @override
  void initState() {
    super.initState();
    _start();
  }

  @override
  void dispose() {
    phone.dispose();
    otp.dispose();
    search.dispose();
    guestName.dispose();
    super.dispose();
  }

  Future<void> _start() async {
    setState(() {
      page = 'splash';
      busy = true;
      error = null;
    });
    try {
      final current = await widget.repositories.auth.restore();
      final list = await widget.repositories.discovery.discover();
      if (mounted) {
        setState(() {
          identity = current;
          properties = list;
          page = 'home';
          busy = false;
        });
      }
    } catch (e) {
      if (mounted) {
        setState(() {
          error = '$e';
          page = 'home';
          busy = false;
        });
      }
    }
  }

  Future<void> _work(Future<void> Function() action, {String? success}) async {
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await action();
      if (mounted) {
        setState(() => busy = false);
        if (success != null) {
          ScaffoldMessenger.of(
            context,
          ).showSnackBar(SnackBar(content: Text(success)));
        }
      }
    } on CustomerSessionExpired catch (e) {
      if (mounted) {
        setState(() {
          identity = null;
          bookings = [];
          page = 'account';
          error = '$e';
          busy = false;
        });
      }
    } catch (e) {
      if (mounted) {
        setState(() {
          error = '$e';
          busy = false;
        });
      }
    }
  }

  void _go(String target) {
    setState(() {
      page = target;
      error = null;
    });
    if (target == 'bookings') _loadBookings();
  }

  Future<void> _loadBookings() async {
    if (identity == null) return;
    await _work(() async {
      bookings = await widget.repositories.bookings.myBookings();
    });
  }

  Future<void> _openProperty(CustomerProperty p) async {
    setState(() {
      selectedProperty = p;
      selectedRoom = null;
      page = 'property';
      error = null;
    });
  }

  Future<void> _openBooking(CustomerBooking b) async {
    setState(() {
      selectedBooking = b;
      selectedHistory = [];
      page = 'bookingDetail';
    });
    await _work(() async {
      selectedBooking = await widget.repositories.bookings.booking(b.id);
      selectedHistory = await widget.repositories.bookings.history(b.id);
    });
  }

  Future<void> _search() async {
    await _work(() async {
      properties = await widget.repositories.discovery.discover(
        query: search.text.trim(),
      );
      page = 'explore';
    });
  }

  Future<void> _sendCode() async {
    final value = phone.text.trim();
    if (!RegExp(r'^\+[1-9]\d{6,14}$').hasMatch(value)) {
      setState(() => error = 'Enter a phone number in +countrycode format.');
      return;
    }
    await _work(() async {
      await widget.repositories.auth.requestCode(
        value,
        onSent: () {
          if (mounted) setState(() => codeSent = true);
        },
        onError: (m) {
          if (mounted) setState(() => error = m);
        },
        onAutoVerified: () {
          _restoreAuth();
        },
      );
    });
  }

  Future<void> _restoreAuth() async {
    await _work(() async {
      identity = await widget.repositories.auth.restore();
      page = 'account';
    });
  }

  Future<void> _verifyCode() async {
    await _work(() async {
      identity = await widget.repositories.auth.verifyCode(otp.text.trim());
      page = 'account';
      codeSent = false;
    }, success: 'Firebase test session verified by the backend');
  }

  Future<void> _sampleAccount() async {
    await _work(() async {
      identity = await widget.repositories.auth.enterSample();
      page = 'account';
    }, success: 'SAMPLE ACCOUNT only · no Firebase identity');
  }

  Future<void> _logout() async {
    await _work(() async {
      await widget.repositories.auth.logout();
      identity = null;
      bookings = [];
      selectedBooking = null;
      codeSent = false;
      page = 'home';
    }, success: 'Signed out');
  }

  String _date(DateTime d) =>
      '${d.day.toString().padLeft(2, '0')}/${d.month.toString().padLeft(2, '0')}/${d.year}';
  Widget _banner() => Container(
    width: double.infinity,
    padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 9),
    color: CustomerBrand.blush,
    child: Text(
      widget.repositories.auth.simulated
          ? 'SAMPLE DATA · Simulated account and listings'
          : 'SAMPLE LISTINGS · Firebase test account',
      textAlign: TextAlign.center,
      style: const TextStyle(
        fontSize: 11,
        letterSpacing: 0.7,
        color: CustomerBrand.burgundy,
        fontWeight: FontWeight.bold,
      ),
    ),
  );
  @override
  Widget build(BuildContext context) {
    if (page == 'splash') {
      return Scaffold(
        body: Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Image.asset(
                'assets/brand/sharannos-logo-transparent.png',
                height: 120,
              ),
              const SizedBox(height: 20),
              const CircularProgressIndicator(),
              const SizedBox(height: 12),
              const Text(
                'Preparing your stay',
                style: TextStyle(color: CustomerBrand.muted),
              ),
            ],
          ),
        ),
      );
    }
    final root = ['home', 'explore', 'bookings', 'account'].contains(page);
    return Scaffold(
      appBar: AppBar(
        backgroundColor: CustomerBrand.cream,
        toolbarHeight: 68,
        leading: root
            ? null
            : IconButton(
                icon: const Icon(Icons.arrow_back),
                onPressed: () => _back(),
              ),
        title: Row(
          children: [
            Image.asset(
              'assets/brand/sharannos-logo-transparent.png',
              height: 48,
              width: 48,
            ),
            const SizedBox(width: 6),
            const Flexible(
              child: Text(
                'SharannOS',
                style: TextStyle(
                  fontFamily: 'serif',
                  fontSize: 25,
                  color: CustomerBrand.burgundy,
                ),
              ),
            ),
          ],
        ),
      ),
      body: SafeArea(
        child: Column(
          children: [
            _banner(),
            if (busy) const LinearProgressIndicator(),
            if (error != null)
              Material(
                color: const Color(0xFFFFEEEE),
                child: ListTile(
                  title: Text(error!, style: const TextStyle(fontSize: 13)),
                  trailing: IconButton(
                    icon: const Icon(Icons.close),
                    onPressed: () => setState(() => error = null),
                  ),
                ),
              ),
            Expanded(
              child: Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 560),
                  child: _body(),
                ),
              ),
            ),
          ],
        ),
      ),
      bottomNavigationBar: root
          ? NavigationBar(
              selectedIndex: switch (page) {
                'home' => 0,
                'explore' => 1,
                'bookings' => 2,
                _ => 3,
              },
              onDestinationSelected: (i) =>
                  _go(['home', 'explore', 'bookings', 'account'][i]),
              destinations: const [
                NavigationDestination(
                  icon: Icon(Icons.home_outlined),
                  label: 'Home',
                ),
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
                  label: 'Account',
                ),
              ],
            )
          : null,
    );
  }

  void _back() {
    setState(() {
      page = switch (page) {
        'property' => 'explore',
        'room' => 'property',
        'dates' => 'room',
        'review' => 'dates',
        'bookingDetail' => 'bookings',
        'login' => 'account',
        _ => 'home',
      };
      error = null;
    });
  }

  Widget _body() => switch (page) {
    'home' => _home(),
    'explore' => _explore(),
    'property' => _property(),
    'room' => _room(),
    'dates' => _dates(),
    'review' => _review(),
    'bookings' => _bookings(),
    'bookingDetail' => _bookingDetail(),
    'login' => _login(),
    _ => _account(),
  };
  Widget _scroll(List<Widget> children) => ListView(
    padding: const EdgeInsets.fromLTRB(18, 18, 18, 32),
    children: children,
  );
  Widget _heading(String title, {String? subtitle}) => Column(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Text(
        title,
        style: const TextStyle(
          fontFamily: 'serif',
          fontSize: 28,
          color: CustomerBrand.burgundy,
          fontWeight: FontWeight.bold,
        ),
      ),
      if (subtitle != null)
        Padding(
          padding: const EdgeInsets.only(top: 6),
          child: Text(
            subtitle,
            style: const TextStyle(color: CustomerBrand.muted),
          ),
        ),
    ],
  );
  Widget _card(Widget child) => Card(
    child: Padding(padding: const EdgeInsets.all(18), child: child),
  );
  Widget _empty(String message, VoidCallback retry) => Column(
    mainAxisAlignment: MainAxisAlignment.center,
    children: [
      const SizedBox(height: 60),
      const Icon(Icons.travel_explore, size: 56, color: CustomerBrand.gold),
      const SizedBox(height: 16),
      Text(message, textAlign: TextAlign.center),
      const SizedBox(height: 16),
      OutlinedButton(onPressed: retry, child: const Text('Retry')),
    ],
  );
  Widget _home() => _scroll([
    _heading(
      'A stay to remember',
      subtitle: 'Discover sample stays inspired by SharannOS.',
    ),
    const SizedBox(height: 20),
    FilledButton.icon(
      onPressed: () => _go('explore'),
      icon: const Icon(Icons.search),
      label: const Text('Find your stay'),
      style: FilledButton.styleFrom(
        backgroundColor: CustomerBrand.burgundy,
        minimumSize: const Size.fromHeight(54),
      ),
    ),
    const SizedBox(height: 26),
    const Text(
      'Featured sample properties',
      style: TextStyle(fontSize: 19, fontWeight: FontWeight.bold),
    ),
    const SizedBox(height: 12),
    for (final p in properties.take(2)) _propertyCard(p),
    const SizedBox(height: 18),
    const Text(
      'Public property discovery is not available in the V1 API. Listings here are SAMPLE DATA.',
      style: TextStyle(color: CustomerBrand.muted, fontSize: 12),
    ),
  ]);
  Widget _explore() => _scroll([
    _heading(
      'Explore stays',
      subtitle: 'Search sample destinations and properties.',
    ),
    const SizedBox(height: 16),
    TextField(
      controller: search,
      onSubmitted: (_) => _search(),
      decoration: InputDecoration(
        hintText: 'City or property',
        prefixIcon: const Icon(Icons.search),
        suffixIcon: IconButton(
          icon: const Icon(Icons.arrow_forward),
          onPressed: _search,
        ),
      ),
    ),
    const SizedBox(height: 18),
    if (properties.isEmpty)
      _empty('No sample stays match your search.', _search)
    else
      for (final p in properties) _propertyCard(p),
  ]);
  Widget _propertyCard(CustomerProperty p) => Card(
    clipBehavior: Clip.antiAlias,
    child: InkWell(
      onTap: () => _openProperty(p),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          _photo(p, height: 150),
          Padding(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'SAMPLE PROPERTY',
                  style: TextStyle(
                    letterSpacing: 1.1,
                    fontSize: 10,
                    color: CustomerBrand.gold,
                    fontWeight: FontWeight.bold,
                  ),
                ),
                const SizedBox(height: 6),
                Text(
                  p.name,
                  style: const TextStyle(
                    fontFamily: 'serif',
                    fontSize: 22,
                    color: CustomerBrand.burgundy,
                  ),
                ),
                Text('${p.city} · ${p.countryCode}'),
                const SizedBox(height: 10),
                const Row(
                  children: [
                    Text('View details'),
                    Spacer(),
                    Icon(Icons.arrow_forward_ios, size: 14),
                  ],
                ),
              ],
            ),
          ),
        ],
      ),
    ),
  );
  Widget _photo(CustomerProperty p, {double height = 190}) {
    final photo = p.media.where((m) => m.kind == 'Image').firstOrNull;
    return SizedBox(
      height: height,
      width: double.infinity,
      child: photo == null
          ? Container(
              color: const Color(0xFFEAD8CC),
              child: const Center(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Icon(
                      Icons.hotel_outlined,
                      size: 58,
                      color: CustomerBrand.burgundy,
                    ),
                    Text(
                      'Photo unavailable · SAMPLE DATA',
                      style: TextStyle(fontSize: 11),
                    ),
                  ],
                ),
              ),
            )
          : Image.network(
              photo.uri,
              fit: BoxFit.cover,
              errorBuilder: (_, _, _) => Container(
                color: CustomerBrand.blush,
                child: const Center(child: Text('Photo unavailable')),
              ),
            ),
    );
  }

  Widget _property() {
    final p = selectedProperty;
    if (p == null) return _empty('Select a property.', () => _go('explore'));
    return _scroll([
      _photo(p, height: 220),
      const SizedBox(height: 18),
      _heading(p.name, subtitle: '${p.city}, ${p.countryCode}'),
      const SizedBox(height: 12),
      Text(p.description),
      const SizedBox(height: 18),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Facilities',
              style: TextStyle(fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 8),
            if (p.facilities.isEmpty)
              const Text('No facilities listed')
            else
              Wrap(
                spacing: 8,
                children: [
                  for (final f in p.facilities) Chip(label: Text(f.name)),
                ],
              ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Location',
              style: TextStyle(fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 6),
            Text('${p.address}, ${p.city}'),
            Text(
              'Time zone: ${p.timeZoneId}',
              style: const TextStyle(color: CustomerBrand.muted),
            ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Policies · sample',
              style: TextStyle(fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 6),
            for (final x in p.policies) Text('${x.kind}: ${x.text}'),
          ],
        ),
      ),
      const SizedBox(height: 20),
      FilledButton(
        onPressed: () => _go('room'),
        style: FilledButton.styleFrom(
          minimumSize: const Size.fromHeight(52),
          backgroundColor: CustomerBrand.burgundy,
        ),
        child: const Text('View room types'),
      ),
    ]);
  }

  Widget _room() {
    final p = selectedProperty;
    if (p == null) return _empty('Select a property.', () => _go('explore'));
    return _scroll([
      _heading('Choose a room', subtitle: '${p.name} · SAMPLE DATA'),
      const SizedBox(height: 16),
      if (p.roomTypes.isEmpty)
        const Text('No room types available.')
      else
        for (final t in p.roomTypes)
          Card(
            child: InkWell(
              onTap: () {
                setState(() {
                  selectedRoom = t;
                  checkIn = null;
                  checkOut = null;
                  availability = null;
                  page = 'dates';
                });
              },
              child: Padding(
                padding: const EdgeInsets.all(18),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      t.name,
                      style: const TextStyle(
                        fontFamily: 'serif',
                        fontSize: 22,
                        color: CustomerBrand.burgundy,
                      ),
                    ),
                    const SizedBox(height: 5),
                    Text('Up to ${t.maxOccupancy} guests per room'),
                    const SizedBox(height: 10),
                    const Text(
                      'Sample nightly base rates can be viewed after date selection. Taxes and final quote are unavailable.',
                      style: TextStyle(
                        color: CustomerBrand.muted,
                        fontSize: 12,
                      ),
                    ),
                    const SizedBox(height: 10),
                    const Row(
                      children: [
                        Text('Select room'),
                        Spacer(),
                        Icon(Icons.arrow_forward_ios, size: 14),
                      ],
                    ),
                  ],
                ),
              ),
            ),
          ),
    ]);
  }

  Future<void> _pickDate(bool arrival) async {
    final now = DateTime.now();
    final first = DateTime(now.year, now.month, now.day);
    final picked = await showDatePicker(
      context: context,
      initialDate: arrival
          ? (checkIn ?? first.add(const Duration(days: 1)))
          : (checkOut ??
                checkIn?.add(const Duration(days: 1)) ??
                first.add(const Duration(days: 2))),
      firstDate: first,
      lastDate: first.add(const Duration(days: 365)),
    );
    if (picked != null) {
      setState(() {
        if (arrival) {
          checkIn = customerDay(picked);
          if (checkOut != null && !checkOut!.isAfter(checkIn!)) checkOut = null;
        } else {
          checkOut = customerDay(picked);
        }
        availability = null;
      });
    }
  }

  Future<void> _checkAvailability() async {
    final t = selectedRoom;
    if (t == null ||
        checkIn == null ||
        checkOut == null ||
        !checkOut!.isAfter(checkIn!)) {
      setState(() => error = 'Select valid check-in and check-out dates.');
      return;
    }
    if (guests > rooms * t.maxOccupancy) {
      setState(() => error = 'Guest count exceeds room-type occupancy.');
      return;
    }
    await _work(() async {
      availability = await widget.repositories.discovery.availability(
        t.id,
        checkIn!,
        checkOut!,
      );
    });
  }

  Widget _dates() {
    final t = selectedRoom;
    if (t == null) return _empty('Select a room type.', () => _go('room'));
    return _scroll([
      _heading(
        'Dates & guests',
        subtitle: '${t.name} · ${selectedProperty?.name ?? ''}',
      ),
      const SizedBox(height: 16),
      _card(
        Column(
          children: [
            ListTile(
              title: const Text('Check-in'),
              subtitle: Text(checkIn == null ? 'Select date' : _date(checkIn!)),
              trailing: const Icon(Icons.calendar_today_outlined),
              onTap: () => _pickDate(true),
            ),
            const Divider(),
            ListTile(
              title: const Text('Check-out'),
              subtitle: Text(
                checkOut == null ? 'Select date' : _date(checkOut!),
              ),
              trailing: const Icon(Icons.calendar_today_outlined),
              onTap: () => _pickDate(false),
            ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      _card(
        Column(
          children: [
            _counter(
              'Rooms',
              rooms,
              () => setState(() {
                if (rooms > 1) rooms--;
                availability = null;
              }),
              () => setState(() {
                rooms++;
                availability = null;
              }),
            ),
            _counter(
              'Guests',
              guests,
              () => setState(() {
                if (guests > 1) guests--;
                availability = null;
              }),
              () => setState(() {
                guests++;
                availability = null;
              }),
            ),
            Text(
              'Maximum ${t.maxOccupancy} guests per room',
              style: const TextStyle(color: CustomerBrand.muted, fontSize: 12),
            ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      TextField(
        controller: guestName,
        onChanged: (_) => setState(() {}),
        decoration: const InputDecoration(
          labelText: 'Primary guest name (for review only)',
        ),
      ),
      const SizedBox(height: 16),
      FilledButton.icon(
        onPressed: busy ? null : _checkAvailability,
        icon: const Icon(Icons.search),
        label: const Text('Check sample availability'),
        style: FilledButton.styleFrom(
          backgroundColor: CustomerBrand.burgundy,
          minimumSize: const Size.fromHeight(50),
        ),
      ),
      if (availability != null)
        Padding(
          padding: const EdgeInsets.only(top: 12),
          child: _card(
            Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  'Minimum available: ${availability!.availableRooms} room(s)',
                  style: const TextStyle(fontWeight: FontWeight.bold),
                ),
                for (final night in availability!.nights)
                  Text(
                    '${_date(night.date)} · ${night.available} available',
                    style: const TextStyle(color: CustomerBrand.muted),
                  ),
              ],
            ),
          ),
        ),
      const SizedBox(height: 14),
      FilledButton(
        onPressed:
            availability != null &&
                availability!.availableRooms >= rooms &&
                guestName.text.trim().isNotEmpty
            ? () => _go('review')
            : null,
        style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(50)),
        child: const Text('Review stay'),
      ),
    ]);
  }

  Widget _counter(
    String label,
    int value,
    VoidCallback minus,
    VoidCallback plus,
  ) => Row(
    children: [
      Expanded(child: Text(label)),
      IconButton(
        onPressed: minus,
        icon: const Icon(Icons.remove_circle_outline),
      ),
      Text('$value', style: const TextStyle(fontWeight: FontWeight.bold)),
      IconButton(onPressed: plus, icon: const Icon(Icons.add_circle_outline)),
    ],
  );
  Widget _review() {
    final t = selectedRoom, p = selectedProperty;
    if (t == null || p == null || checkIn == null || checkOut == null) {
      return _empty('Select a stay first.', () => _go('dates'));
    }
    return FutureBuilder<List<CustomerNightRate?>>(
      future: _reviewRates(t, checkIn!, checkOut!),
      builder: (ctx, snapshot) {
        final rates = snapshot.data;
        final complete = rates != null && rates.every((r) => r != null);
        final subtotal = complete
            ? rates.whereType<CustomerNightRate>().fold<double>(
                    0,
                    (sum, r) => sum + r.baseAmount,
                  ) *
                  rooms
            : null;
        return _scroll([
          _heading(
            'Review your stay',
            subtitle: 'SAMPLE DATA · No booking will be created',
          ),
          const SizedBox(height: 16),
          _card(
            Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  p.name,
                  style: const TextStyle(
                    fontSize: 19,
                    fontWeight: FontWeight.bold,
                  ),
                ),
                Text(t.name),
                Text('${_date(checkIn!)} to ${_date(checkOut!)}'),
                Text('$rooms room(s) · $guests guest(s)'),
                Text('Primary guest: ${guestName.text.trim()}'),
              ],
            ),
          ),
          const SizedBox(height: 12),
          _card(
            Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'Price breakdown · sample base rates',
                  style: TextStyle(fontWeight: FontWeight.bold),
                ),
                const SizedBox(height: 10),
                if (snapshot.connectionState == ConnectionState.waiting)
                  const LinearProgressIndicator()
                else if (snapshot.hasError)
                  Text('Rate lookup unavailable: ${snapshot.error}')
                else if (rates != null)
                  for (final rate in rates)
                    Text(
                      rate == null
                          ? 'Nightly base rate unavailable'
                          : '${_date(rate.date)} · ${t.currency} ${rate.baseAmount.toStringAsFixed(2)} × $rooms',
                    ),
                const Divider(height: 22),
                Text(
                  'Base subtotal: ${subtotal == null ? 'Unavailable' : '${t.currency} ${subtotal.toStringAsFixed(2)}'}',
                ),
                const Text('Taxes: Unconfigured'),
                const Text('Charges: Unconfigured'),
                const Text(
                  'Grand total: Unavailable · no backend quote',
                  style: TextStyle(
                    fontWeight: FontWeight.bold,
                    color: CustomerBrand.burgundy,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 12),
          _card(
            RadioGroup<String>(
              groupValue: paymentMode,
              onChanged: (v) => setState(() => paymentMode = v!),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'Payment preference',
                    style: TextStyle(fontWeight: FontWeight.bold),
                  ),
                  RadioListTile<String>(
                    title: const Text('Pay at Hotel'),
                    subtitle: const Text(
                      'Only after a valid booking hold exists',
                    ),
                    value: 'PayAtHotel',
                  ),
                  RadioListTile<String>(
                    title: const Text('Online Payment'),
                    subtitle: const Text(
                      'Requires future verified provider processing',
                    ),
                    value: 'Online',
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: 12),
          const Text(
            'Booking submission is disabled: backend quote/tax rules and inventory-hold duration are not configured. No reservation or payment is made.',
            style: TextStyle(color: CustomerBrand.muted),
          ),
          const SizedBox(height: 12),
          const FilledButton(
            onPressed: null,
            child: Text('Booking unavailable'),
          ),
        ]);
      },
    );
  }

  Future<List<CustomerNightRate?>> _reviewRates(
    CustomerRoomType type,
    DateTime start,
    DateTime end,
  ) async {
    final results = <CustomerNightRate?>[];
    for (
      var day = start;
      day.isBefore(end);
      day = day.add(const Duration(days: 1))
    ) {
      results.add(
        await widget.repositories.discovery.nightlyBaseRate(
          type.ratePlanId,
          day,
        ),
      );
    }
    return results;
  }

  Widget _bookings() {
    if (identity == null) {
      return _scroll([
        _heading('My Bookings'),
        const SizedBox(height: 20),
        const Text('Sign in to view your own bookings.'),
        const SizedBox(height: 16),
        FilledButton(
          onPressed: () => _go('login'),
          child: const Text('Sign in'),
        ),
      ]);
    }
    if (bookings.isEmpty) {
      return _empty('No bookings found for this account.', _loadBookings);
    }
    return _scroll([
      _heading(
        'My Bookings',
        subtitle: identity!.simulated
            ? 'Sample bookings only'
            : 'Your backend booking records',
      ),
      const SizedBox(height: 16),
      for (final b in bookings)
        Card(
          child: InkWell(
            onTap: () => _openBooking(b),
            child: Padding(
              padding: const EdgeInsets.all(18),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    _propertyName(b.propertyId),
                    style: const TextStyle(
                      fontFamily: 'serif',
                      fontSize: 21,
                      color: CustomerBrand.burgundy,
                    ),
                  ),
                  const SizedBox(height: 6),
                  Text('${_date(b.checkIn)} to ${_date(b.checkOut)}'),
                  Text('${b.paymentMode} · ${b.status}'),
                  const SizedBox(height: 10),
                  const Row(
                    children: [
                      Text('View booking'),
                      Spacer(),
                      Icon(Icons.arrow_forward_ios, size: 14),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ),
    ]);
  }

  String _propertyName(String id) =>
      properties.where((p) => p.id == id).firstOrNull?.name ??
      'Property ${id.substring(0, 8).toUpperCase()}';
  Widget _bookingDetail() {
    final b = selectedBooking;
    if (b == null) {
      return _empty('Open a booking from My Bookings.', () => _go('bookings'));
    }
    final confirmed = b.status == 'Confirmed';
    return _scroll([
      _heading(
        confirmed ? 'Booking confirmation' : 'Booking details',
        subtitle: identity?.simulated == true
            ? 'SAMPLE BOOKING · no backend reservation'
            : 'Backend booking record',
      ),
      const SizedBox(height: 14),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              _propertyName(b.propertyId),
              style: const TextStyle(
                fontFamily: 'serif',
                fontSize: 22,
                color: CustomerBrand.burgundy,
              ),
            ),
            Text('Reference: ${b.id}'),
            Text('Status: ${b.status}'),
            Text('Payment mode: ${b.paymentMode}'),
            Text('${_date(b.checkIn)} to ${_date(b.checkOut)}'),
            Text('${b.quantity} room(s) · ${b.guests.length} guest(s)'),
            for (final g in b.guests)
              Text('${g.name}${g.primary ? ' · primary' : ''}'),
          ],
        ),
      ),
      const SizedBox(height: 12),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Immutable booking price snapshot',
              style: TextStyle(fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 8),
            for (final r in b.price.nightly)
              Text(
                '${_date(r.date)} · ${b.price.currency} ${r.baseAmount.toStringAsFixed(2)} per room',
              ),
            const Divider(),
            Text(
              'Base: ${b.price.currency} ${b.price.baseTotal.toStringAsFixed(2)}',
            ),
            for (final line in b.price.taxes)
              Text('Tax ${line.code}: ${line.amount.toStringAsFixed(2)}'),
            for (final line in b.price.charges)
              Text('Charge ${line.code}: ${line.amount.toStringAsFixed(2)}'),
            Text(
              'Tax total: ${b.price.currency} ${b.price.taxTotal.toStringAsFixed(2)}',
            ),
            Text(
              'Charge total: ${b.price.currency} ${b.price.chargeTotal.toStringAsFixed(2)}',
            ),
            Text(
              'Grand total: ${b.price.currency} ${b.price.grandTotal.toStringAsFixed(2)}',
              style: const TextStyle(
                fontWeight: FontWeight.bold,
                color: CustomerBrand.burgundy,
              ),
            ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Policy snapshot',
              style: TextStyle(fontWeight: FontWeight.bold),
            ),
            for (final p in b.policy.policies)
              Padding(
                padding: const EdgeInsets.only(top: 6),
                child: Text('${p.kind}: ${p.text}'),
              ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Booking history',
              style: TextStyle(fontWeight: FontWeight.bold),
            ),
            if (selectedHistory.isEmpty)
              const Text('No history loaded.')
            else
              for (final h in selectedHistory)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  title: Text('${h.from ?? 'New'} → ${h.to}'),
                  subtitle: Text('${h.actorKind} · ${h.reason}'),
                ),
          ],
        ),
      ),
      if (['PendingOnlinePayment', 'Confirmed'].contains(b.status))
        Padding(
          padding: const EdgeInsets.only(top: 12),
          child: OutlinedButton.icon(
            onPressed: busy ? null : () => _cancel(b),
            icon: const Icon(Icons.cancel_outlined),
            label: Text(
              identity?.simulated == true
                  ? 'Cancel sample booking'
                  : 'Cancel booking',
            ),
          ),
        ),
      const SizedBox(height: 10),
      if (b.paymentMode == 'Online')
        const Text(
          'Online payment is not captured by this app. Pending remains pending until verified provider confirmation.',
          style: TextStyle(color: CustomerBrand.muted),
        ),
    ]);
  }

  Future<void> _cancel(CustomerBooking b) async {
    final yes = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(
          identity?.simulated == true
              ? 'Cancel sample booking?'
              : 'Cancel booking?',
        ),
        content: const Text(
          'Cancellation is permitted only from supported booking states. The backend determines the final result.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Keep booking'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Cancel'),
          ),
        ],
      ),
    );
    if (yes == true) {
      await _work(
        () async {
          selectedBooking = await widget.repositories.bookings.cancel(b.id);
          selectedHistory = await widget.repositories.bookings.history(b.id);
          bookings = await widget.repositories.bookings.myBookings();
        },
        success: identity?.simulated == true
            ? 'Sample booking cancelled locally · no backend change'
            : 'Booking cancellation returned by the backend',
      );
    }
  }

  Widget _login() => _scroll([
    _heading(
      'Phone sign in',
      subtitle: widget.repositories.auth.simulated
          ? 'Firebase is not configured. OTP is unavailable in sample mode.'
          : 'Use only a configured Firebase Console test phone number.',
    ),
    const SizedBox(height: 18),
    TextField(
      controller: phone,
      keyboardType: TextInputType.phone,
      enabled: !widget.repositories.auth.simulated,
      decoration: const InputDecoration(
        labelText: 'Test phone number (+countrycode...)',
      ),
    ),
    const SizedBox(height: 12),
    FilledButton(
      onPressed: busy || widget.repositories.auth.simulated ? null : _sendCode,
      style: FilledButton.styleFrom(
        minimumSize: const Size.fromHeight(50),
        backgroundColor: CustomerBrand.burgundy,
      ),
      child: const Text('Request Firebase test OTP'),
    ),
    if (codeSent) ...[
      const SizedBox(height: 14),
      TextField(
        controller: otp,
        keyboardType: TextInputType.number,
        decoration: const InputDecoration(
          labelText: 'OTP configured in Firebase Console',
        ),
      ),
      const SizedBox(height: 10),
      FilledButton(
        onPressed: busy ? null : _verifyCode,
        child: const Text('Verify and restore session'),
      ),
    ],
    if (widget.repositories.auth.simulated) ...[
      const SizedBox(height: 18),
      const Text(
        'No local OTP is accepted. A simulated account is available to inspect the UI and sample bookings.',
        style: TextStyle(color: CustomerBrand.muted),
      ),
      const SizedBox(height: 12),
      OutlinedButton(
        onPressed: _sampleAccount,
        child: const Text('Enter SAMPLE ACCOUNT'),
      ),
    ],
    const SizedBox(height: 18),
    const Text(
      'No production SMS or credentials are configured in this app.',
      style: TextStyle(fontSize: 12, color: CustomerBrand.muted),
    ),
  ]);
  Widget _account() {
    final user = identity;
    if (user == null) {
      return _scroll([
        _heading('Your account'),
        const SizedBox(height: 18),
        const Text('Sign in to restore your customer profile and bookings.'),
        const SizedBox(height: 14),
        FilledButton(
          onPressed: () => _go('login'),
          child: const Text('Phone sign in'),
        ),
        if (error != null)
          TextButton(
            onPressed: _start,
            child: const Text('Retry session restoration'),
          ),
      ]);
    }
    return _scroll([
      _heading(
        'Your account',
        subtitle: user.simulated
            ? 'SIMULATED ACCOUNT · not a verified Firebase identity'
            : 'Firebase test session verified by the backend',
      ),
      const SizedBox(height: 18),
      _card(
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              user.name.isEmpty ? 'Name not set' : user.name,
              style: const TextStyle(fontSize: 21, fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 6),
            Text(
              user.phone.isEmpty
                  ? 'No verified phone in sample mode'
                  : user.phone,
            ),
            Text('Account status: ${user.status}'),
            Text(
              'Customer ID: ${user.id}',
              style: const TextStyle(fontSize: 11, color: CustomerBrand.muted),
            ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      OutlinedButton.icon(
        onPressed: busy ? null : _editProfile,
        icon: const Icon(Icons.edit_outlined),
        label: const Text('Edit display name'),
      ),
      const SizedBox(height: 10),
      OutlinedButton.icon(
        onPressed: () => _go('bookings'),
        icon: const Icon(Icons.luggage_outlined),
        label: const Text('My Bookings'),
      ),
      const SizedBox(height: 20),
      FilledButton.icon(
        onPressed: busy ? null : _logout,
        icon: const Icon(Icons.logout),
        label: const Text('Log out'),
      ),
    ]);
  }

  Future<void> _editProfile() async {
    final input = TextEditingController(text: identity?.name ?? '');
    final value = await showDialog<String>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(
          identity?.simulated == true ? 'Edit SAMPLE profile' : 'Edit profile',
        ),
        content: TextField(
          controller: input,
          decoration: const InputDecoration(labelText: 'Display name'),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(ctx, input.text),
            child: const Text('Save'),
          ),
        ],
      ),
    );
    if (value != null) {
      await _work(
        () async {
          identity = await widget.repositories.profile.updateDisplayName(value);
        },
        success: identity?.simulated == true
            ? 'Sample profile updated locally'
            : 'Profile updated by the backend',
      );
    }
  }
}
