# Architecture decisions

The approved V1 blueprint calls for one role-aware staff web app, one separate customer mobile app, and a four-layer .NET 10 backend. The six official roles are SharannOSSuperAdmin, OrganizationAdmin, HotelManager, FrontDesk, Accounts, and Customer. Public discovery and availability are anonymous policies, not roles. This folder will hold reviewed architecture records in later tasks.

Task 2A implements staff membership and permission scope rules in Domain/Application. Staff users have at most one active membership per organization; the platform Super Admin membership has no organization ID. HotelManager, FrontDesk and Accounts need active assignments for property access. OrganizationAdmin covers only its organization. Inactive users, memberships, properties and assignments lose effective access. Customer authentication is separate and pending.
