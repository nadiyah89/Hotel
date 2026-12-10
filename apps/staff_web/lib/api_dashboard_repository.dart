import 'dashboard_data.dart';

/// Transport is supplied by the future authenticated staff API integration.
/// It must attach the staff JWT, handle refresh cookies/CSRF and surface 401/403.
abstract class StaffApiTransport {
  Future<Map<String, dynamic>> request(String method, String path, {Map<String, dynamic>? body});
}

/// Implements existing backend operations. Platform-wide registers have no list
/// endpoints yet, so load deliberately fails rather than inventing a response.
class ApiDashboardRepository implements DashboardRepository {
  ApiDashboardRepository(this.transport);
  final StaffApiTransport transport;

  @override Future<StaffSession?> restoreSession() async {
    final profile = await transport.request('GET', '/api/v1/staff-auth/me');
    final memberships = profile['memberships'] as List<dynamic>? ?? [];
    final permissions = <String>{};
    for (final membership in memberships) {
      if (membership is Map) permissions.addAll((membership['permissions'] as List<dynamic>? ?? []).whereType<String>());
    }
    final role = memberships.isEmpty ? '' : (memberships.first as Map)['role']?.toString() ?? '';
    return StaffSession(profile['displayName']?.toString() ?? '', role, permissions);
  }
  @override Future<StaffSession> signInDemo() => Future.error(UnsupportedError('Demo sign-in is available only in the mock repository. Real staff login requires credentials and MFA.'));
  @override Future<void> signOut() async { await transport.request('POST', '/api/v1/staff-auth/logout'); }
  @override Future<DashboardSnapshot> load() => Future.error(UnsupportedError('Platform-wide organization, property, booking and membership list endpoints are not implemented. Configure scoped readers before enabling API mode.'));
  @override Future<void> createOrganization(StaffSession actor, String name) async { await transport.request('POST', '/api/v1/organizations/', body: {'name': name}); }
  @override Future<void> submitProperty(StaffSession actor, String id) async { await transport.request('POST', '/api/v1/properties/$id/submit-approval'); }
  @override Future<void> approveProperty(StaffSession actor, String id) async { await transport.request('POST', '/api/v1/properties/$id/approve'); }
  @override Future<void> publishProperty(StaffSession actor, String id) async { await transport.request('POST', '/api/v1/properties/$id/publish'); }
  @override Future<void> draftSubscriptionPlan(StaffSession actor, String name) async {
    throw UnsupportedError('A stable idempotency key generator and authenticated transport are required before API plan drafts.');
  }
  @override Future<void> setStaffActive(StaffSession actor, String membershipId, bool active) async {
    if (active) throw UnsupportedError('Membership activation endpoint does not exist.');
    await transport.request('POST', '/api/v1/staff-memberships/$membershipId/deactivate');
  }
  @override Future<void> assignProperty(StaffSession actor, String membershipId, String propertyId) async {
    await transport.request('POST', '/api/v1/staff-memberships/$membershipId/property-assignments', body: {'propertyId': propertyId});
  }
}
