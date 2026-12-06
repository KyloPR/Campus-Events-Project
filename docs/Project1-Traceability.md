# Project 1 - CEMS traceability and acceptance evidence

## Requirement status legend

- PLANNED: implementation is scheduled.
- DEFERRED: work has an explicitly approved deferral.
- PARTIAL: only part of the required scope is complete or observed.
- IMPLEMENTED-UNVERIFIED: implementation exists; relevant observed evidence is outstanding.
- VERIFIED FOR LESSON SLICE: a bounded behavior was observed successfully.
- FAILED: an executed check did not meet expectation.

## Requirement and acceptance records

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001-UC-008, AC-001-AC-007 | MVC controllers, services, models, Identity and EF Core | Existing and Lesson 8 HTTP/relational suite | VERIFIED FOR LESSON SLICE | 26 tests passed on 2026-12-06; deployed evidence pending. |
| UC-006, FR-REG-009-010 | `EventsController.Registrations`, registration view model and Razor view | Owner, foreign-owner and dual-role HTTP tests | VERIFIED FOR LESSON SLICE | Automated evidence added in Lesson 8. |
| UC-007-UC-008, FR-ADM-001-007 | Admin controllers, role/category views, cancellation action | Admin HTTP tests | VERIFIED FOR LESSON SLICE | Automated evidence added in Lesson 8. |
| BR-CAT-001-002 | Category migration and guarded category controller | Unique-name and protected-deletion tests | VERIFIED FOR LESSON SLICE | SQL Server collation and unique index; test host also exercises guard logic. |
| NFR-SEC-005, AC-009 | `HomeController.Error`, shared Error Razor view | Direct `/Home/Error` and non-Development fault procedure | IMPLEMENTED-UNVERIFIED | Rebuild and browser/HTTP verification pending. |
| OPS-ACCOUNT | Account POST rate limiter and Identity lockout review | Local HTTP limiter test | VERIFIED FOR LESSON SLICE | The 28-test suite includes allowed and 429 account POST evidence. Replenishment timing remains a manual follow-up. |
| OPS-HTTP-LOG | Metadata-only ASP.NET Core HTTP logging | Log configuration; GET/429/500 redaction test pending | IMPLEMENTED-UNVERIFIED | Field allowlist is method, path, status and duration. |
| OPS-PRIV | Runtime/migration/DBA separation record | Production privilege check | PARTIAL | Azure SQL and host principals pending approval. |
| OPS-DATA | Participant data inventory and security event fields | Security-event and redaction test | IMPLEMENTED-UNVERIFIED | Restricted logs must be tested. |
| AC-010 | `CampusEvents.Tests` cumulative suite | `dotnet test` | VERIFIED FOR LESSON SLICE | 28 passed on 2026-12-06. |
| AC-012 | Release artifact and deployment workflow | Azure host, migration and live smoke test | BLOCKED | No instructor-approved host or Azure subscription supplied. |
| AC-013 | README and repository documentation | Repository layout and commands | IMPLEMENTED-UNVERIFIED | Final README and actual environment evidence pending. |

## Evidence context

- Date: 2026-12-06
- Environment: Windows, .NET SDK 10.0.202, EF CLI 10.0.12, SQLite HTTP test host
- Procedure: `dotnet test .\CampusEvents.Tests\CampusEvents.Tests.csproj --nologo --verbosity minimal`
- Observed outcome: 28 passed, 0 failed
- Commit/repository reference: updated on `lesson-09`; final commit pending
