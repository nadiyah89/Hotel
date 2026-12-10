# V1 RBAC integration

Protected staff endpoints require a validated staff JWT and a live permission from an active membership. `EndpointPermissions` maps each endpoint name to one permission code and rejects unmapped protected routes at startup. Identity session and Super Admin MFA checks remain in JWT validation. Authorization never uses roles, permissions, or scope IDs from client claims or request bodies as grants.

Application use cases enforce the requested resource: OrganizationAdmin within its organization; HotelManager and FrontDesk within active property assignments; Accounts within assigned property financial records. Organization-wide financial views require OrganizationAdmin or audited Super Admin. Nested booking and payment access resolves the record first, then checks its property or customer owner. Super Admin platform access is audited by `StaffScopeAuthorizer`.

Property publication uses draft → pending approval → approved → published. Authorized property staff submit; audited Super Admin approves and publishes. Customer routes remain on the separate, currently unavailable customer authentication scheme. Firebase verification is deferred to Task 3D.
