# CEMS Requirements Traceability Matrix

| Requirement | Implementation | Verification |
|---|---|---|
| UC-001 / FR-SRH-001–009 | `EventsController.Index`, `EventSearchViewModel`, `Views/Events/Index.cshtml` | Public catalog regression tests; manual verification of chronological ordering, filters, and retained pagination state |
| UC-002 / FR-ACC-001–007 | ASP.NET Identity, `AccountController`, login/register views | Build and HTTP registration/login checks |
| UC-003–004 / FR-REG-001–008 | `RegistrationService`, `RegistrationsController`, Registration entity/migration | Service and database regression tests |
| UC-005 / FR-EVT-001–011 | Organizer event lifecycle and ownership checks | Build and lifecycle regression tests |
| UC-006 / FR-REG-009–010 | `EventsController.Registrations`, organizer registration view model and view | Owner/foreign/dual-role verification |
| UC-007 / FR-ADM-001–002, 005–007 | Administrator users/categories controllers and protected views | Role and category persistence checks |
| UC-008 / FR-ADM-003–004 | `AdminController.Events/CancelEvent` and paginated administration view | Page and cancellation verification |
| BR-AUT-001–004 | Identity roles plus server-side ownership predicates | Authorization regression tests |
| BR-CAT-001–002 | Application validation and provider-specific case-insensitive unique category index | Duplicate and referenced-category checks |
| BR-REG-001–004 | Participant, status, time, capacity, duplicate, and transaction checks | Registration service tests |
| DB-001 | SQLite for local/test runs and SQL Server for Production with provider-specific EF migrations | Provider model and migration-isolation test |
| SEC-BOOT-001 | Production Administrator is provisioned only from complete protected one-time settings; existing non-Administrator identities cannot be elevated | Administrator bootstrap service regression test |
| AC-005–010 | Anti-forgery, 404/400/AccessDenied handling, persisted-state checks | Automated and manual evidence |
| AC-010 (current evidence) | Registration duplicate/capacity, category uniqueness and CRUD with in-use deletion rejection, public HTTP routes, Participant registration/cancellation, Administrator denial, invalid page size, Organizer event create/publish/edit/cancel/delete lifecycle, cross-Organizer edit/cancel denial, organizer role grant/removal, roster access, dual-role roster access, and protected Administrator bootstrap behavior | 17 automated tests passing locally; HTTP/service tests use isolated SQLite, with separate SQL Server model/migration verification |
| AC-012 | Azure deployment workflow and live HTTPS smoke test | Windows Basic B1 Web App with Always On and Azure SQL serverless provisioned; OIDC configured; Release ZIP deployed; public HTTPS `/Events` manually and automatically verified. CI, Azure deployment, and the HTTPS smoke test passed on commit `9849973` |
