# CEMS Project 1 - Requirements Traceability Matrix

**Document status:** Final project working record

**Repository:** https://github.com/KyloPR/Campus-Events-Project

**Live URL:** https://campus-events-michael-fqayd9f6aegxcjhx.westus2-01.azurewebsites.net/Events

**Final local Lesson 9 commit:** `72a8b3f` · **Lesson 10 deployed commit (CD run #2):** `6ab20d4`

## Status legend

- `VERIFIED`: observed code and/or executable evidence satisfies the requirement
- `IMPLEMENTED-UNVERIFIED`: implemented but the required observed evidence is pending
- `PARTIAL`: only part of the requirement scope is complete
- `BLOCKED`: external infrastructure, policy or supplied resource prevents completion

## Requirements and acceptance evidence

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001 / FR-SRH-001-FR-SRH-009 / AC-001 | `Controllers/EventsController.cs`, `ViewModels/EventSearchViewModel.cs`, Events Razor views | Inherited/public and bounded-page tests; CD smoke test `GET /Events` passed on Azure; full deployed walkthrough pending | PARTIAL | Public browse/filter/paging/Details implementation exists. |
| UC-002 / FR-ACC-001-FR-ACC-007 / AC-002 | `Controllers/AccountController.cs`, Identity configuration, account Razor views | HTTP account tests; live deployed evidence pending | PARTIAL | Login/register/logout and cookie configuration exist. |
| UC-003 / UC-004 / FR-REG-001-FR-REG-008 / AC-004 | `Controllers/RegistrationsController.cs`, `Services/RegistrationService.cs` | 28-test cumulative suite, including registration scenarios | VERIFIED | Duplicate, cancellation, ownership and capacity behavior included in executable tests. |
| UC-005 / FR-EVT-001-FR-EVT-011 / BR-EVT-001-BR-EVT-010 / AC-003 | Organizer event lifecycle controller/actions and views | Lifecycle HTTP tests | VERIFIED | Create/edit/publish/cancel/delete behavior included. |
| UC-006 / FR-REG-009-FR-REG-010 / AC-006 | Organizer registrations action/view | Owner, foreign-owner and dual-role HTTP tests | VERIFIED | Includes participant count, remaining capacity and owner scope. |
| UC-007 / FR-ADM-001-FR-ADM-002 / AC-007 | `Controllers/AdminUsersController.cs`, Admin user views | Administrator role-management tests | VERIFIED | Grant/remove changes only Organizer membership. |
| UC-008 / FR-ADM-003-FR-ADM-007 / AC-007 | `Controllers/AdminController.cs`, category controller/views | Admin paging, cancellation and category HTTP tests | VERIFIED | Cross-owner list, role guard and category constraints included. |
| BR-REG-002-BR-REG-004 / BR-EVT-009 / BR-CAT-001-BR-CAT-002 / AC-005 | EF migrations, service transactions, indexes and FK restrictions | Relational and HTTP tests; all 4 migrations applied to Azure SQL `cemsdb` on 2026-12-09 | VERIFIED | Database integrity and capacity invariants covered locally. |
| BR-AUT-001-BR-AUT-004 / NFR-SEC-001 | Controller authorization and ownership predicates | Direct-route HTTP tests and role/owner scenarios | VERIFIED | Server authorization remains independent of navigation visibility. |
| NFR-SEC-002 | ASP.NET Core Identity password handling | Framework configuration review and authentication tests | PARTIAL | Passwords are not stored in plaintext; production account bootstrap remains pending. |
| NFR-SEC-003 | State-changing POST anti-forgery attributes and Tag Helpers | Missing-token tests and source review | VERIFIED | Applicable state-changing actions validate anti-forgery tokens. |
| NFR-SEC-004 | User secrets, ignored configuration and host settings | Repository secret review; Azure connection string held in App Service configuration; GitHub uses OIDC (no stored Azure password) | IMPLEMENTED-UNVERIFIED | Downloaded App Service logs removed from the repository and ignored on 2026-12-09. |
| NFR-SEC-005 / AC-009 | `HomeController.Error`, `Views/Shared/Error.cshtml` | Direct Error route test; hosted 500 fault pending | PARTIAL | Neutral 500 response is implemented; deployed negative-disclosure evidence pending. |
| NFR-PER-001 | Public browse/Details routes | Timing procedure not executed | PARTIAL | Approximate two-second manual/deployment measurement pending. |
| NFR-PER-002 | EF composed public and Administrator queries | Source/query review | PARTIAL | 10/25/50 database-side retrieval is implemented; SQL observation pending. |
| NFR-USA-001-NFR-USA-004 | MVC/Razor navigation, feedback and confirmation views | Browser/manual task matrix | IMPLEMENTED-UNVERIFIED | Manual browser evidence pending. |
| NFR-ACC-001-NFR-ACC-003 | Semantic Razor labels, headings and pagination | Keyboard/browser audit pending | IMPLEMENTED-UNVERIFIED | Manual accessibility evidence pending. |
| NFR-REL-001-NFR-REL-003 / AC-008 | EF persistence and SQL constraints | 28-test suite; deployed restart evidence pending | PARTIAL | Automated persistence covered; deployed restart evidence pending. |
| NFR-COM-001-NFR-COM-002 | Razor/CSS responsive UI | Two-browser/mobile/desktop checks pending | IMPLEMENTED-UNVERIFIED | Manual compatibility evidence pending. |
| AC-010 | `CampusEvents.Tests` | `dotnet test` locally (Release, 2026-12-09) and in CEMS CI on PR #1 and CD run #2 (2026-12-10) | VERIFIED | 28 tests passed, 0 failed. Tests use in-memory SQLite. |
| AC-011 | Security, usability, accessibility, reliability and compatibility | Cumulative quality checks | PARTIAL | Automated behavior exists; final manual quality matrix remains pending. |
| AC-012 | Release artifact and deployment workflow | CEMS Azure Deploy run #2: CI → ZIP checksum verification → OIDC login → ZIP deploy → HTTPS smoke test passed | PARTIAL | Deployment verified; use-case acceptance on the deployed URL pending (demo). |
| AC-013 | README and repository instructions | README updated 2026-12-10 with clone/build/test, CI/CD, manual deployment, migration procedure and live URL | VERIFIED | |

## Operational controls

| Control | Evidence / Artifact | Status |
| --- | --- | --- |
| Account POST limiter | `Program.cs`, account actions and HTTP tests | VERIFIED locally |
| Identity lockout decision | `lockoutOnFailure: false` remains documented | IMPLEMENTED-UNVERIFIED |
| Metadata-only HTTP logging | `Program.cs`, `appsettings.Development.json` | IMPLEMENTED-UNVERIFIED |
| Event-row concurrency lock | `Services/EventWriteLock.cs` and writer updates | IMPLEMENTED-UNVERIFIED on SQL Server gate (automated tests use SQLite) |
| SQL runtime/migration separation | Deployment identity `cems-github-deployer` (Website Contributor, Web App scope only); migrations run separately by the operator with a temporary firewall rule | PARTIAL - dedicated limited runtime SQL user not yet created |
| Data inventory/redaction | `docs/Production-Readiness.md` | PARTIAL |
| Dependency/advisory review | `System.Security.Cryptography.Pkcs` updated 10.0.12 → 10.0.13 (CVE-2026-84008); `dotnet list package --vulnerable` reports none on 2026-12-09 | VERIFIED |
| SOP/runbook/playbook | `docs/Operations-SOP.md`, `docs/Recovery-and-Incident-Response.md` | IMPLEMENTED-UNVERIFIED |
| Release artifact | CD run #2 ZIP SHA-256 `F046ECA6793F7D23FCB8E72936603018599F151F17AEADDAB125295859ED3B8A`, verified by the deploy job before release | VERIFIED |

## CI/CD evidence

- CI workflow: `.github/workflows/cems-ci.yml`
- CD workflow: `.github/workflows/cems-deploy-azure.yml`
- CI run (PR #1): https://github.com/KyloPR/Campus-Events-Project/actions/runs/48660048344
- CD run #2: https://github.com/KyloPR/Campus-Events-Project/actions/runs/48664152980
- Authentication: OpenID Connect, user-assigned identity `cems-github-deployer`, federated credentials trusted only for `main` of this repository
- Live deployed URL: https://campus-events-michael-fqayd9f6aegxcjhx.westus2-01.azurewebsites.net/Events

## Deployment evidence

| Field | Value |
| --- | --- |
| Repository URL | https://github.com/KyloPR/Campus-Events-Project |
| Repository visibility | Public (verified 2026-12-10) |
| Host | Azure App Service `campus-events-michael` (Windows, Free F1, West US 2) |
| Database | Azure SQL `cemsdb` on `campuseventsmichael` |
| Manual release 1 | Commit `68809b4`, ZIP SHA-256 `CC5AD47DBE7979E0FF4AC56F0FA3A89B3061ADABF5C39EAD43DAB6807D437C06`, deployment ID `94f16511e1474fa0b3b354afb33e11d1` |
| CD release (run #2) | Commit `6ab20d4`, ZIP SHA-256 `F046ECA6793F7D23FCB8E72936603018599F151F17AEADDAB125295859ED3B8A` |
| Migration state | 4 migrations applied (`InitialCemsCatalog`, `AddIdentitySupport`, `AddParticipantRegistrations`, `EnforceCategoryNameUniqueness`) |
| Build/test | 28 tests passed (local and GitHub Actions) |

## Failures found and corrected

| Date | Failure | Root cause | Correction |
| --- | --- | --- | --- |
| 2026-12-06 | CEMS Azure Deploy run #1 failed | Inherited workflows built only the app project (test binaries missing), smoke test used the wrong host name, no OIDC identity or GitHub secrets | Workflows corrected (solution build, checksum file, `AZURE_WEBAPP_HOST`); OIDC identity, role and federated credentials created; run #2 passed |
| 2026-12-09 | HTTP 500 on `/Events` after successful ZIP deploy | `Invalid object name 'Events'` (SQL error 208): migrations never applied to Azure `cemsdb` | Applied the 4 migrations from the operator machine through a temporary firewall rule |
| 2026-12-09 | High/moderate package advisories | `System.Security.Cryptography.Pkcs` 10.0.12 | Updated to 10.0.13 |

## Known limitations

- Automated tests use in-memory SQLite; SQL Server–specific behavior (Event-row locking, migrations) is not covered by CI.
- Data Protection keys are not encrypted at rest (`No XML encryptor configured`); key persistence across restarts pending review.
- App Service runtime stack shows .NET v11.0 while the app targets net10.0; the app runs correctly.
