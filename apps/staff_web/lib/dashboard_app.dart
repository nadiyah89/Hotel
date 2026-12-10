import 'package:flutter/material.dart';
import 'dashboard_data.dart';

abstract final class Palette {
  static const burgundy = Color(0xFF5B0D20);
  static const gold = Color(0xFFAE8952);
  static const cream = Color(0xFFF8F5F1);
  static const muted = Color(0xFF756F6B);
  static const border = Color(0xFFE9E0D8);
}

class DashboardApp extends StatelessWidget {
  const DashboardApp({super.key, this.repository});
  final DashboardRepository? repository;
  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'SharannOS V1', debugShowCheckedModeBanner: false,
    theme: ThemeData(useMaterial3: true, scaffoldBackgroundColor: Palette.cream,
      colorScheme: ColorScheme.fromSeed(seedColor: Palette.burgundy),
      cardTheme: CardThemeData(color: Colors.white, elevation: 0,
        shape: RoundedRectangleBorder(side: const BorderSide(color: Palette.border), borderRadius: BorderRadius.circular(12)))),
    home: DashboardScreen(repository: repository ?? MockDashboardRepository()),
  );
}

class DashboardScreen extends StatefulWidget {
  const DashboardScreen({super.key, required this.repository});
  final DashboardRepository repository;
  @override State<DashboardScreen> createState() => _DashboardScreenState();
}

class _DashboardScreenState extends State<DashboardScreen> {
  static const nav = [
    ('Command Center', Icons.dashboard_outlined, StaffPermissions.organizationRead),
    ('Organizations', Icons.apartment_outlined, StaffPermissions.organizationRead),
    ('Properties', Icons.hotel_outlined, StaffPermissions.propertyRead),
    ('Reservations', Icons.calendar_month_outlined, StaffPermissions.bookingRead),
    ('Finance', Icons.account_balance_wallet_outlined, StaffPermissions.financeRead),
    ('Access & Audit', Icons.admin_panel_settings_outlined, StaffPermissions.staffManage),
    ('Account', Icons.person_outline, ''),
  ];
  StaffSession? actor;
  DashboardSnapshot? snapshot;
  bool loading = true;
  String? error;
  int page = 0, financeTab = 0, propertyTab = 0;
  String query = '', filter = 'All';
  String? selectedId;

  @override void initState() { super.initState(); _restore(); }
  Future<void> _restore() async {
    try { final a = await widget.repository.restoreSession(); final s = a == null ? null : await widget.repository.load();
      if (mounted) setState(() { actor = a; snapshot = s; loading = false; });
    } catch (e) { if (mounted) setState(() { error = '$e'; loading = false; }); }
  }
  Future<void> _enter() async {
    setState(() { loading = true; error = null; });
    try { final a = await widget.repository.signInDemo(); final s = await widget.repository.load();
      if (mounted) setState(() { actor = a; snapshot = s; loading = false; });
    } catch (e) { if (mounted) setState(() { error = '$e'; loading = false; }); }
  }
  Future<void> _exit() async { await widget.repository.signOut(); if (mounted) setState(() { actor = null; snapshot = null; page = 0; selectedId = null; }); }
  Future<void> _run(Future<void> Function() action) async {
    setState(() { loading = true; error = null; });
    try { await action(); final s = await widget.repository.load(); if (mounted) { setState(() { snapshot = s; loading = false; });
      ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('Sample data updated locally · no backend write'))); }
    } catch (e) { if (mounted) setState(() { error = '$e'; loading = false; }); }
  }
  bool _can(String permission) => permission.isEmpty || (actor?.can(permission) ?? false);
  void _go(int index, bool drawer) { setState(() { page = index; selectedId = null; query = ''; filter = 'All'; }); if (drawer) Navigator.pop(context); }
  String _short(String id) => id.length >= 8 ? id.substring(0, 8).toUpperCase() : id;
  String _date(DateTime d) => '${d.day}/${d.month}/${d.year}';
  String _org(String id) { for (final x in snapshot!.organizations) { if (x.id == id) return x.name; } return _short(id); }
  String _property(String id) { for (final x in snapshot!.properties) { if (x.id == id) return x.name; } return _short(id); }
  String _roomType(String id) { for (final x in snapshot!.roomTypes) { if (x.id == id) return x.name; } return _short(id); }
  bool _match(String text, String status) => text.toLowerCase().contains(query) && (filter == 'All' || filter == status);
  Widget _table(List<String> headings, List<List<String>> records, void Function(int)? select) =>
    SingleChildScrollView(scrollDirection: Axis.horizontal, child: DataTable(
      headingRowColor: WidgetStateProperty.all(const Color(0xFFF5EEE8)),
      columns: [for (final heading in headings) DataColumn(label: Text(heading, style: const TextStyle(fontWeight: FontWeight.bold, color: Palette.burgundy)))],
      rows: [for (var i = 0; i < records.length; i++) DataRow(onSelectChanged: select == null ? null : (_) => select(i), cells: [for (final cell in records[i]) DataCell(Text(cell))])],
    ));

  @override Widget build(BuildContext context) {
    if (actor == null) { return Scaffold(body: Center(child: SizedBox(width: 440, child: Card(child: Padding(padding: const EdgeInsets.all(30), child: Column(mainAxisSize: MainAxisSize.min, children: [
      Image.asset('assets/brand/sharannos-logo-transparent.png', height: 100), const SizedBox(height: 18),
      const Text('Super Admin preview', style: TextStyle(fontSize: 22, color: Palette.burgundy, fontWeight: FontWeight.bold)),
      const SizedBox(height: 10), const Text('SAMPLE DATA · Simulated context only. No backend login, MFA or JWT session.', textAlign: TextAlign.center),
      const SizedBox(height: 18), if (loading) const CircularProgressIndicator() else FilledButton(onPressed: _enter, child: const Text('Open sample dashboard')),
      if (error != null) Text(error!, style: const TextStyle(color: Colors.red)),
    ])))))); }
    final wide = MediaQuery.sizeOf(context).width >= 900;
    final shell = Scaffold(appBar: AppBar(backgroundColor: Colors.white, title: Text(nav[page].$1, style: const TextStyle(fontSize: 17, color: Palette.burgundy, fontWeight: FontWeight.w700)),
      actions: const [Padding(padding: EdgeInsets.symmetric(horizontal: 14), child: Center(child: Chip(label: Text('SAMPLE DATA'))))]),
      drawer: wide ? null : Drawer(child: _sidebar(true)), body: Stack(children: [SingleChildScrollView(padding: EdgeInsets.all(wide ? 28 : 16), child: Center(child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 1280), child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        const Text('SHARANNOS V1  /  PLATFORM WORKSPACE', style: TextStyle(fontSize: 11, letterSpacing: 1.3, color: Palette.muted)),
        const SizedBox(height: 8), Text(nav[page].$1, style: const TextStyle(fontFamily: 'serif', fontSize: 31, fontWeight: FontWeight.bold, color: Palette.burgundy)),
        const SizedBox(height: 6), const Text('Illustrative records. The backend remains authoritative for permissions and scope.', style: TextStyle(color: Palette.muted)),
        if (error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Card(color: const Color(0xFFFFEEEE), child: ListTile(title: Text(error!), trailing: IconButton(icon: const Icon(Icons.close), onPressed: () => setState(() => error = null))))),
        const SizedBox(height: 24), _content(),
      ])))), if (loading) const Positioned.fill(child: ColoredBox(color: Color(0x66FFFFFF), child: Center(child: CircularProgressIndicator())))]));
    return wide ? Row(children: [SizedBox(width: 236, child: _sidebar(false)), Expanded(child: shell)]) : shell;
  }
  Widget _sidebar(bool drawer) => Material(color: Colors.white, child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
    Padding(padding: const EdgeInsets.all(18), child: Image.asset('assets/brand/sharannos-logo-transparent.png', height: 76)),
    const Padding(padding: EdgeInsets.fromLTRB(18, 4, 18, 16), child: Text('PLATFORM ADMINISTRATION', style: TextStyle(fontSize: 10, letterSpacing: 1.2, color: Palette.muted))),
    for (var i = 0; i < nav.length; i++) if (_can(nav[i].$3)) ListTile(dense: true, selected: page == i, selectedTileColor: const Color(0xFFF3E9E0), selectedColor: Palette.burgundy,
      leading: Icon(nav[i].$2, size: 19), title: Text(nav[i].$1, style: const TextStyle(fontSize: 13)), onTap: () => _go(i, drawer)),
    const Spacer(), const Divider(), Padding(padding: const EdgeInsets.all(18), child: Text('${actor!.role}\nSAMPLE DATA', style: const TextStyle(fontSize: 11, color: Palette.muted))),
  ]));
  Widget _content() => switch (page) { 0 => _command(), 1 => _organizations(), 2 => _properties(), 3 => _reservations(), 4 => _finance(), 5 => _access(), _ => _account() };
  Widget _search(List<String> states) => Wrap(spacing: 12, runSpacing: 10, crossAxisAlignment: WrapCrossAlignment.center, children: [
    SizedBox(width: 270, child: TextField(key: const Key('record-search'), decoration: const InputDecoration(prefixIcon: Icon(Icons.search), hintText: 'Search sample records', border: OutlineInputBorder(), isDense: true), onChanged: (v) => setState(() => query = v.toLowerCase()))),
    if (states.isNotEmpty) DropdownButton<String>(value: filter, items: ['All', ...states].map((s) => DropdownMenuItem(value: s, child: Text(s))).toList(), onChanged: (v) => setState(() => filter = v!)),
  ]);
  Future<String?> _ask(String title, String label) async {
    final input = TextEditingController();
    final value = await showDialog<String>(context: context, builder: (context) => AlertDialog(title: Text(title), content: TextField(controller: input, autofocus: true, decoration: InputDecoration(labelText: label)), actions: [TextButton(onPressed: () => Navigator.pop(context), child: const Text('Cancel')), FilledButton(onPressed: () => Navigator.pop(context, input.text), child: const Text('Save sample'))]));
    return value;
  }
  Widget _command() {
    final d = snapshot!; final pending = d.properties.where((p) => p.status == 'PendingApproval').toList();
    return Column(children: [Wrap(spacing: 12, runSpacing: 12, children: [Metric('ORGANIZATIONS', d.organizations.length, Icons.apartment), Metric('PROPERTIES', d.properties.length, Icons.hotel), Metric('APPROVALS', pending.length, Icons.fact_check), Metric('RESERVATIONS', d.bookings.length, Icons.calendar_month)]),
      const SizedBox(height: 18), Panel('Property approval queue', pending.isEmpty ? const EmptyText('No properties awaiting approval.') : Column(children: [for (final p in pending) ListTile(title: Text(p.name), subtitle: Text(_org(p.organizationId)), trailing: TextButton(onPressed: () { _go(2, false); setState(() => selectedId = p.id); }, child: const Text('Review')))])),
      const SizedBox(height: 16), LayoutBuilder(builder: (context, c) => c.maxWidth < 700 ? Column(children: [_exceptions(), const SizedBox(height: 16), _activity()]) : Row(crossAxisAlignment: CrossAxisAlignment.start, children: [Expanded(child: _exceptions()), const SizedBox(width: 16), Expanded(child: _activity())]))]);
  }
  Widget _exceptions() => const Panel('Exceptions', EmptyText('No sample exceptions. A platform aggregate endpoint is not available.'));
  Widget _activity() => Panel('Recent activity · sample', Column(children: [for (final a in snapshot!.audit.take(5)) ListTile(dense: true, leading: const Icon(Icons.history, color: Palette.gold), title: Text(a.action), subtitle: Text('${a.actor} · ${a.target}'))]));
  Widget _organizations() {
    final items = snapshot!.organizations.where((o) => _match('${o.name} ${o.id}', o.status)).toList();
    final detail = snapshot!.organizations.where((o) => o.id == selectedId).firstOrNull;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Wrap(spacing: 12, runSpacing: 10, children: [_search(const ['Active', 'Inactive']), if (_can(StaffPermissions.organizationManage)) FilledButton.icon(onPressed: () async { final name = await _ask('Create organization · sample', 'Name'); if (name != null && name.trim().isNotEmpty) _run(() => widget.repository.createOrganization(actor!, name)); }, icon: const Icon(Icons.add), label: const Text('Create organization'))]),
      const SizedBox(height: 16), Panel('Organizations · ${items.length}', items.isEmpty ? const EmptyText('No matching organizations.') : MediaQuery.sizeOf(context).width >= 900
        ? _table(const ['ORGANIZATION', 'REFERENCE', 'STATUS'], [for (final o in items) [o.name, _short(o.id), o.status]], (i) => setState(() => selectedId = items[i].id))
        : Column(children: [for (final o in items) ListTile(title: Text(o.name), subtitle: Text(_short(o.id)), trailing: StateChip(o.status), onTap: () => setState(() => selectedId = o.id))])),
      if (detail != null) Padding(padding: const EdgeInsets.only(top: 16), child: Panel('Organization details', Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(detail.name, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.bold)), Text('ID: ${detail.id}'), Text('Status: ${detail.status}'), Text('Properties: ${snapshot!.properties.where((p) => p.organizationId == detail.id).length}'), const SizedBox(height: 10), const Text('Membership and subscription views are available in their respective sections.')]))),
    ]);
  }
  Widget _properties() {
    final items = snapshot!.properties.where((p) => _match('${p.name} ${p.city} ${_org(p.organizationId)}', p.status)).toList();
    final detail = snapshot!.properties.where((p) => p.id == selectedId).firstOrNull;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [_search(const ['Draft', 'PendingApproval', 'Approved', 'Published']), const SizedBox(height: 16),
      Panel('Property register · ${items.length}', items.isEmpty ? const EmptyText('No matching properties.') : MediaQuery.sizeOf(context).width >= 900
        ? _table(const ['PROPERTY', 'ORGANIZATION', 'CITY', 'STATUS'], [for (final p in items) [p.name, _org(p.organizationId), p.city, p.status]], (i) => setState(() => selectedId = items[i].id))
        : Column(children: [for (final p in items) ListTile(title: Text(p.name), subtitle: Text('${_org(p.organizationId)} · ${p.city}'), trailing: StateChip(p.status), onTap: () => setState(() => selectedId = p.id))])),
      if (detail != null) Padding(padding: const EdgeInsets.only(top: 16), child: Panel('Property, catalog, inventory & pricing · sample', Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(detail.name, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.bold)), Text('${detail.city} · ${_org(detail.organizationId)}'), Text('ID: ${detail.id}'),
        const Divider(height: 28), Wrap(spacing: 24, children: [Text('Room types: ${detail.roomTypes}'), Text('Illustrative physical capacity: ${detail.capacity}'), StateChip(detail.status)]),
        const SizedBox(height: 12), SingleChildScrollView(scrollDirection: Axis.horizontal, child: Row(children: [
          for (var i = 0; i < 3; i++) Padding(padding: const EdgeInsets.only(right: 8), child: ChoiceChip(label: Text(['Catalog', 'Inventory', 'Pricing'][i]), selected: propertyTab == i, onSelected: (_) => setState(() => propertyTab = i))),
        ])), const SizedBox(height: 12),
        if (propertyTab == 0) ...[
          _table(const ['ROOM TYPE', 'MAX OCCUPANCY', 'STATUS'], [for (final r in snapshot!.roomTypes.where((r) => r.propertyId == detail.id)) [r.name, '${r.maxOccupancy}', r.active ? 'Active' : 'Inactive']], null),
          const Text('Sample catalog excerpt. Facilities, media, policies and physical rooms require property-scoped reads.', style: TextStyle(color: Palette.muted)),
        ],
        if (propertyTab == 1) snapshot!.inventory.where((r) => snapshot!.roomTypes.any((t) => t.id == r.roomTypeId && t.propertyId == detail.id)).isEmpty
          ? const EmptyText('No sample inventory for this property.')
          : _table(const ['DATE', 'ROOM TYPE', 'CAPACITY', 'MANUAL BLOCK', 'MAINTENANCE', 'RESERVED', 'AVAILABLE'], [for (final r in snapshot!.inventory.where((r) => snapshot!.roomTypes.any((t) => t.id == r.roomTypeId && t.propertyId == detail.id))) [_date(r.date), _roomType(r.roomTypeId), '${r.physicalCapacity}', '${r.manualBlocked}', '${r.maintenanceBlocked}', '${r.reservedQuantity}', '${r.available}']], null),
        if (propertyTab == 2) snapshot!.nightlyRates.where((r) => snapshot!.roomTypes.any((t) => t.id == r.roomTypeId && t.propertyId == detail.id)).isEmpty
          ? const EmptyText('No sample nightly prices for this property.')
          : _table(const ['DATE', 'ROOM TYPE', 'RATE PLAN', 'CURRENCY', 'BASE RATE'], [for (final r in snapshot!.nightlyRates.where((r) => snapshot!.roomTypes.any((t) => t.id == r.roomTypeId && t.propertyId == detail.id))) [_date(r.date), _roomType(r.roomTypeId), r.ratePlanName, r.currency, r.baseAmount.toStringAsFixed(2)]], null),
        const SizedBox(height: 14),
        Wrap(spacing: 8, children: [if (detail.status == 'Draft' && _can(StaffPermissions.propertySubmit)) OutlinedButton(onPressed: () => _run(() => widget.repository.submitProperty(actor!, detail.id)), child: const Text('Submit · sample')),
          if (detail.status == 'PendingApproval' && _can(StaffPermissions.propertyApprove)) FilledButton(onPressed: () => _run(() => widget.repository.approveProperty(actor!, detail.id)), child: const Text('Approve · sample')),
          if (detail.status == 'Approved' && _can(StaffPermissions.propertyApprove)) FilledButton(onPressed: () => _run(() => widget.repository.publishProperty(actor!, detail.id)), child: const Text('Publish · sample'))]),
      ]))),
    ]);
  }
  Widget _reservations() {
    final items = snapshot!.bookings.where((b) => _match('${b.id} ${b.guest} ${_property(b.propertyId)}', b.status)).toList();
    final detail = snapshot!.bookings.where((b) => b.id == selectedId).firstOrNull;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [_search(const ['Held', 'PendingOnlinePayment', 'Confirmed', 'CheckedIn', 'CheckedOut', 'Completed', 'Cancelled', 'Expired']), const SizedBox(height: 16),
      Panel('Reservation register · ${items.length}', items.isEmpty ? const EmptyText('No matching reservations.') : MediaQuery.sizeOf(context).width >= 900
        ? _table(const ['BOOKING', 'GUEST', 'PROPERTY', 'STAY', 'STATUS'], [for (final b in items) [_short(b.id), b.guest, _property(b.propertyId), '${_date(b.checkIn)} – ${_date(b.checkOut)}', b.status]], (i) => setState(() => selectedId = items[i].id))
        : Column(children: [for (final b in items) ListTile(title: Text('${b.guest} · ${_short(b.id)}'), subtitle: Text('${_property(b.propertyId)} · ${_date(b.checkIn)} – ${_date(b.checkOut)}'), trailing: StateChip(b.status), onTap: () => setState(() => selectedId = b.id))])),
      if (detail != null) Padding(padding: const EdgeInsets.only(top: 16), child: Panel('Booking detail & history · sample', Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(detail.guest, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.bold)), Text('ID: ${detail.id}'), Text('Property: ${_property(detail.propertyId)}'), Text('Room type: ${detail.roomType}'), Text('Stay: ${_date(detail.checkIn)} to ${_date(detail.checkOut)}'), Text('Payment choice: ${detail.paymentOption}'), Text('Current status: ${detail.status}'), const Divider(height: 26),
        _table(const ['WHEN', 'FROM', 'TO', 'ACTOR', 'REASON'], [for (final h in snapshot!.bookingHistory.where((h) => h.bookingId == detail.id)) ['${_date(h.at)} ${h.at.hour.toString().padLeft(2, '0')}:${h.at.minute.toString().padLeft(2, '0')}', h.from ?? '—', h.to, h.actorKind, h.reason]], null),
        const SizedBox(height: 10), const Text('Immutable price and policy snapshots require the booking detail API. Sample amounts and terms are omitted.'), const SizedBox(height: 10), const Text('Booking, stay and payment actions require live inventory, ownership and scope checks and are disabled here.', style: TextStyle(color: Palette.muted))]))),
    ]);
  }
  Widget _finance() {
    const tabs = ['Customer payments & refunds', 'Hotel subscriptions', 'Hotel booking fees', 'Reconciliation'];
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [const Panel('Financial separation', Text('Customer room payments, hotel subscriptions and hotel booking fees are separate streams. SAMPLE DATA only; no payment, refund or settlement is simulated.')), const SizedBox(height: 16),
      SingleChildScrollView(scrollDirection: Axis.horizontal, child: Row(children: [for (var i = 0; i < tabs.length; i++) Padding(padding: const EdgeInsets.only(right: 8), child: ChoiceChip(label: Text(tabs[i]), selected: financeTab == i, onSelected: (_) => setState(() => financeTab = i)))])), const SizedBox(height: 16),
      if (financeTab == 0) const Panel('Customer payments & refunds', EmptyText('No verified payments or refunds in sample data. Capture and refund submission are unavailable.')),
      if (financeTab == 1) Panel('Hotel subscriptions', Column(crossAxisAlignment: CrossAxisAlignment.start, children: [for (final f in snapshot!.finances.where((f) => f.stream == 'HotelSubscription')) ListTile(title: Text(f.description), subtitle: Text('Unpriced plan draft · ${_short(f.id)}'), trailing: StateChip(f.status)),
        if (_can(StaffPermissions.subscriptionManage)) OutlinedButton.icon(onPressed: () async { final name = await _ask('Draft plan · sample', 'Plan name'); if (name != null && name.trim().isNotEmpty) _run(() => widget.repository.draftSubscriptionPlan(actor!, name)); }, icon: const Icon(Icons.add), label: const Text('Draft unpriced plan · sample')),
        const Text('Pricing, invoices and payments are disabled pending commercial approval.', style: TextStyle(color: Palette.muted))])),
      if (financeTab == 2) const Panel('Hotel booking fees', EmptyText('No fee accruals or settlements. Rates and settlement rules are not approved.')),
      if (financeTab == 3) const Panel('Reconciliation', EmptyText('No reconciliation records. Live ledger and exception reads require organization-scoped APIs.')),
    ]);
  }
  Widget _access() {
    final items = snapshot!.staff.where((s) => _match('${s.name} ${s.role} ${s.organizationId ?? ''}', s.active ? 'Active' : 'Inactive')).toList();
    final detail = snapshot!.staff.where((s) => s.id == selectedId).firstOrNull;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [_search(const ['Active', 'Inactive']), const SizedBox(height: 16),
      Panel('Staff memberships · sample', items.isEmpty ? const EmptyText('No matching memberships.') : MediaQuery.sizeOf(context).width >= 900
        ? _table(const ['STAFF', 'ROLE', 'ORGANIZATION', 'STATUS'], [for (final s in items) [s.name, s.role, s.organizationId == null ? 'Platform' : _org(s.organizationId!), s.active ? 'Active' : 'Inactive']], (i) => setState(() => selectedId = items[i].id))
        : Column(children: [for (final s in items) ListTile(title: Text(s.name), subtitle: Text('${s.role} · ${s.organizationId == null ? 'Platform' : _org(s.organizationId!)}'), trailing: StateChip(s.active ? 'Active' : 'Inactive'), onTap: () => setState(() => selectedId = s.id))])),
      if (detail != null) Padding(padding: const EdgeInsets.only(top: 16), child: Panel('Membership & property assignments', Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${detail.name} · ${detail.role}', style: const TextStyle(fontWeight: FontWeight.bold)), Text('ID: ${detail.id}'), Text('Assignments: ${detail.propertyIds.isEmpty ? 'None / organization-wide' : detail.propertyIds.map(_property).join(', ')}'), const SizedBox(height: 12),
        Wrap(spacing: 8, children: [if (detail.active && detail.organizationId != null && _can(StaffPermissions.staffManage)) OutlinedButton(onPressed: () => _run(() => widget.repository.setStaffActive(actor!, detail.id, false)), child: const Text('Deactivate · sample')),
          if (detail.active && detail.organizationId != null && detail.role != 'OrganizationAdmin' && _can(StaffPermissions.staffManage)) OutlinedButton(onPressed: () => _assign(detail), child: const Text('Assign property · sample'))]),
        const SizedBox(height: 8), const Text('Super Admin provisioning and staff registration are excluded.', style: TextStyle(color: Palette.muted)),
      ]))), const SizedBox(height: 16), _activity(),
    ]);
  }
  Future<void> _assign(StaffMemberRecord person) async {
    final options = snapshot!.properties.where((p) => p.organizationId == person.organizationId && !person.propertyIds.contains(p.id)).toList();
    if (options.isEmpty) { ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('No unassigned properties in this organization.'))); return; }
    final id = await showDialog<String>(context: context, builder: (context) => SimpleDialog(title: const Text('Assign property · sample'), children: [for (final p in options) SimpleDialogOption(onPressed: () => Navigator.pop(context, p.id), child: Text(p.name))]));
    if (id != null) _run(() => widget.repository.assignProperty(actor!, person.id, id));
  }
  Widget _account() => Panel('Staff context · simulated', Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(actor!.name, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.bold)), Text(actor!.role), const SizedBox(height: 10), Text('Sample permission codes: ${actor!.permissions.length}'), const Text('MFA: not verified in sample mode'), const Text('Session: in-memory preview, no JWT or refresh token'), const SizedBox(height: 14), FilledButton.icon(onPressed: _exit, icon: const Icon(Icons.logout), label: const Text('Leave sample dashboard'))]));
}

class Panel extends StatelessWidget { const Panel(this.title, this.child, {super.key}); final String title; final Widget child; @override Widget build(BuildContext context) => Card(child: Padding(padding: const EdgeInsets.all(20), child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold, color: Palette.burgundy)), const SizedBox(height: 12), child]))); }
class EmptyText extends StatelessWidget { const EmptyText(this.value, {super.key}); final String value; @override Widget build(BuildContext context) => Padding(padding: const EdgeInsets.symmetric(vertical: 18), child: Text(value, style: const TextStyle(color: Palette.muted))); }
class StateChip extends StatelessWidget { const StateChip(this.value, {super.key}); final String value; @override Widget build(BuildContext context) => Chip(label: Text(value, style: const TextStyle(fontSize: 11)), backgroundColor: const Color(0xFFF3E9E0), side: BorderSide.none, visualDensity: VisualDensity.compact); }
class Metric extends StatelessWidget { const Metric(this.label, this.count, this.icon, {super.key}); final String label; final int count; final IconData icon; @override Widget build(BuildContext context) => SizedBox(width: 205, child: Card(child: Padding(padding: const EdgeInsets.all(18), child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Row(children: [Expanded(child: Text(label, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 11, color: Palette.muted))), Icon(icon, size: 18, color: Palette.gold)]), const SizedBox(height: 12), Text('$count', style: const TextStyle(fontSize: 26, fontWeight: FontWeight.bold, color: Palette.burgundy))])))); }
