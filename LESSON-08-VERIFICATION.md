# Lesson 8 Verification Record

Date: 2026-12-06

## Automated Evidence

Environment:
- OS: Windows
- Target: .NET 10.0
- Test host: ASP.NET Core MVC test host with SQLite in-memory persistence
- Fixed application time: 2026-05-08 09:00 UTC

Command:

```powershell
dotnet test .\CampusEvents.Tests\CampusEvents.Tests.csproj --nologo --verbosity minimal
```

Result:
- Total: 26
- Passed: 26
- Failed: 0
- Skipped: 0
- Duration: 30.2 seconds

## Requirement Coverage

| SRS reference | Implementation artifact | Automated evidence |
| --- | --- | --- |
| UC-006, FR-REG-009-010 | `EventsController.Registrations`, `OrganizerRegistrationViewModel`, `Views/Events/Registrations.cshtml` | Owned-event participant projection, foreign-owner denial, and dual-role exception tests |
| UC-007, FR-ADM-001-002 | `AdminUsersController`, `AdminUserViewModel`, `Views/AdminUsers/Index.cshtml` | Organizer grant/removal persistence tests |
| UC-008, FR-ADM-003-004, FR-EVT-010 | `AdminController`, `AdminEventsViewModel`, `Views/Admin/Events.cshtml` | 10/25/50 list behavior, invalid page-size refusal, and guarded cross-owner cancellation tests |
| FR-ADM-005-007, BR-CAT-001-002 | `AdminCategoriesController`, `CategoryInputModel`, category migration and views | Case-variant duplicate rejection and unused-category deletion guard tests |
| BR-AUT-001-004, FR-ACC-006 | Role and resource authorization checks | Ordinary-role route refusal and ownership-boundary tests |

## Manual Evidence Status

The following require browser/session observation and are not claimed as completed by automated tests:

- Organizer, Administrator, and Category UI screenshots
- Sign-out/sign-in after an Organizer role change
- Browser navigation and responsive presentation
- In-use and unused Category deletion confirmation presentation
- Persistence observations after manual refused operations

## Build Evidence

```powershell
dotnet build .\CampusEvents.csproj --nologo
```

Result: succeeded. The build reports advisories for `System.Security.Cryptography.Pkcs` 9.0.11 (NU1902 and NU1903); these are retained for Lesson 9 dependency review.
