# CEMS Project 1 - Requirements Traceability Matrix

**Document status:** Final project working record

**Repository:** https://github.com/KyloPR/Campus-Events-Project

**Final local Lesson 9 commit:** `72a8b3f`

## Status legend

- `VERIFIED`: observed code and/or executable evidence satisfies the requirement
- `IMPLEMENTED-UNVERIFIED`: implemented but the required observed evidence is pending
- `PARTIAL`: only part of the requirement scope is complete
- `BLOCKED`: external infrastructure, policy or supplied resource prevents completion

## Requirements and acceptance evidence

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001 / FR-SRH-001-FR-SRH-009 / AC-001 | `Controllers/EventsController.cs`, `ViewModels/EventSearchViewModel.cs`, Events Razor views | Inherited/public and bounded-page tests; manual deployed evidence pending | PARTIAL | Public browse/filter/paging/Details implementation exists. |
| UC-002 / FR-ACC-001-FR-ACC-007 / AC-002 | `Controllers/AccountController.cs`, Identity configuration, account Razor views | HTTP account tests; live deployed evidence pending | PARTIAL | Login/register/logout and cookie configuration exist. |
| UC-003 / UC-004 / FR-REG-001-FR-REG-008 / AC-004 | `Controllers/RegistrationsController.cs`, `Services/RegistrationService.cs` | 28-test cumulative suite, including registration scenarios | VERIFIED | Duplicate, cancellation, ownership and capacity behavior included in executable tests. |
| UC-005 / FR-EVT-001-FR-EVT-011 / BR-EVT-001-BR-EVT-010 / AC-003 | Organizer event lifecycle controller/actions and views | Lifecycle HTTP tests | VERIFIED | Create/edit/publish/cancel/delete behavior included. |
| UC-006 / FR-REG-009-FR-REG-010 / AC-006 | Organizer registrations action/view | Owner, foreign-owner and dual-role HTTP tests | VERIFIED | Includes participant count, remaining capacity and owner scope. |
| UC-007 / FR-ADM-001-FR-ADM-002 / AC-007 | `Controllers/AdminUsersController.cs`, Admin user views | Administrator role-management tests | VERIFIED | Grant/remove changes only Organizer membership. |
| UC-008 / FR-ADM-003-FR-ADM-007 / AC-007 | `Controllers/AdminController.cs`, category controller/views | Admin paging, cancellation and category HTTP tests | VERIFIED | Cross-owner list, role guard and category constraints included. |
| BR-REG-002-BR-REG-004 / BR-EVT-009 / BR-CAT-001-BR-CAT-002 / AC-005 | EF migrations, service transactions, indexes and FK restrictions | Relational and HTTP tests | VERIFIED | Database integrity and capacity invariants covered locally. |
| BR-AUT-001-BR-AUT-004 / NFR-SEC-001 | Controller authorization and ownership predicates | Direct-route HTTP tests and role/owner scenarios | VERIFIED | Server authorization remains independent of navigation visibility. |
| NFR-SEC-002 | ASP.NET Core Identity password handling | Framework configuration review and authentication tests | PARTIAL | Passwords are not stored in plaintext; production account bootstrap remains pending. |
| NFR-SEC-003 | State-changing POST anti-forgery attributes and Tag Helpers | Missing-token tests and source review | VERIFIED | Applicable state-changing actions validate anti-forgery tokens. |
| NFR-SEC-004 | User secrets, ignored configuration and host settings | Repository secret review | IMPLEMENTED-UNVERIFIED | Live production secret source not exercised. |
| NFR-SEC-005 / AC-009 | `HomeController.Error`, `Views/Shared/Error.cshtml` | Direct Error route test; hosted 500 fault pending | PARTIAL | Neutral 500 response is implemented; deployed negative-disclosure evidence pending. |
| NFR-PER-001 | Public browse/Details routes | Timing procedure not executed | PARTIAL | Approximate two-second manual/deployment measurement pending. |
| NFR-PER-002 | EF composed public and Administrator queries | Source/query review | PARTIAL | 10/25/50 database-side retrieval is implemented; SQL observation pending. |
| NFR-USA-001-NFR-USA-004 | MVC/Razor navigation, feedback and confirmation views | Browser/manual task matrix | IMPLEMENTED-UNVERIFIED | Manual browser evidence pending. |
| NFR-ACC-001-NFR-ACC-003 | Semantic Razor labels, headings and pagination | Keyboard/browser audit pending | IMPLEMENTED-UNVERIFIED | Manual accessibility evidence pending. |
| NFR-REL-001-NFR-REL-003 / AC-008 | EF persistence and SQL constraints | 28-test suite and refresh behavior pending | PARTIAL | Automated persistence covered; deployed restart evidence pending. |
| NFR-COM-001-NFR-COM-002 | Razor/CSS responsive UI | Two-browser/mobile/desktop checks pending | IMPLEMENTED-UNVERIFIED | Manual compatibility evidence pending. |
| AC-010 | `CampusEvents.Tests` | `dotnet test` on 2026-12-06 | VERIFIED | 28 tests passed, 0 failed. |
| AC-011 | Security, usability, accessibility, reliability and compatibility | Cumulative quality checks | PARTIAL | Automated behavior exists; final manual quality matrix remains pending. |
| AC-012 | Release artifact and instructor-approved deployment | Local Release digest; live host pending | BLOCKED | No approved Azure/SQL target or live URL supplied. |
| AC-013 | README and repository instructions | Repository layout and command review | PARTIAL | README is present; final public URL and deployed schema evidence pending. |

## Operational controls

| Control | Evidence / Artifact | Status |
| --- | --- | --- |
| Account POST limiter | `Program.cs`, account actions and HTTP tests | VERIFIED locally |
| Identity lockout decision | `lockoutOnFailure: false` remains documented | IMPLEMENTED-UNVERIFIED |
| Metadata-only HTTP logging | `Program.cs`, `appsettings.Development.json` | IMPLEMENTED-UNVERIFIED |
| Event-row concurrency lock | `Services/EventWriteLock.cs` and writer updates | IMPLEMENTED-UNVERIFIED on SQL Server gate |
| SQL runtime/migration separation | `docs/Production-Readiness.md` | BLOCKED |
| Data inventory/redaction | `docs/Production-Readiness.md` | PARTIAL |
| Dependency/advisory review | NuGet audit on 2026-12-06 | PARTIAL - unresolved PKCS advisories |
| SOP/runbook/playbook | `docs/Operations-SOP.md`, `docs/Recovery-and-Incident-Response.md` | IMPLEMENTED-UNVERIFIED |
| Release artifact | Local ZIP SHA-256 `A7A5B95CFF482116ED7467F44BBA9E71FDAB6B8C3FC58183A96665C4E650F31D` | VERIFIED locally |

## CI/CD evidence

- CI workflow: `.github/workflows/cems-ci.yml`
- CD workflow: `.github/workflows/cems-deploy-azure.yml`
- Live GitHub Actions run: NOT RECORDED
- Live deployed URL: NOT RECORDED

## Deployment evidence

| Field | Value |
| --- | --- |
| Repository URL | https://github.com/KyloPR/Campus-Events-Project |
| Repository visibility | MUST be set Public before submission |
| Final local commit | `72a8b3f` |
| Deployed URL | Pending instructor-approved host |
| Migration state | Pending approved target |
| Build/test | 28 tests passed locally on 2026-12-06 |
