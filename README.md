# Campus Events Management System (CEMS)

CEMS is an ASP.NET Core MVC/Razor application using Identity, EF Core, SQL Server, project-owned CSS, and xUnit authenticated HTTP/relational tests.

## Repository layout

- `CampusEvents.csproj`: application project
- `CampusEvents.Tests/`: xUnit test project
- `Controllers/`, `Models/`, `Services/`, `Views/`, `ViewModels/`: application code
- `docs/Project1-Traceability.md`: SRS and acceptance evidence
- `docs/Production-Readiness.md`: operational controls and owners
- `docs/Operations-SOP.md`: deployment and promotion procedure
- `docs/Recovery-and-Incident-Response.md`: outage and security response

## Prerequisites

- .NET 10 SDK. Current development SDK: 10.0.202.
- EF Core CLI 10.0.12.
- SQL Server or LocalDB for application development. The HTTP test project uses an isolated SQLite database for its current host fixture.
- SQL Server is required for actual migration and lock-gate verification.

## Development configuration

Use isolated SQL Server data. Configure `ConnectionStrings:DefaultConnection` through `appsettings.Development.json`, user secrets or an environment variable.

Typical user-secrets setup:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDb;Trusted_Connection=True;MultipleActiveResultSets=true"
dotnet user-secrets set "Organizer:Email" "organizer@example.test"
dotnet user-secrets set "Organizer:Password" "<development-only-password>"
```

Development seeding is gated by the Development environment. Do not deploy Development credentials or seed accounts to Production.

## Database and application

```powershell
dotnet ef migrations list --project .\CampusEvents.csproj --startup-project .\CampusEvents.csproj
dotnet ef database update --project .\CampusEvents.csproj --startup-project .\CampusEvents.csproj
dotnet run --project .\CampusEvents.csproj
```

## Automated tests

```powershell
dotnet build .\CampusEvents.csproj
dotnet test .\CampusEvents.Tests\CampusEvents.Tests.csproj
```

## Lesson 9 controls

- Account Login and Register POST endpoints use a fixed-window `account-post` limiter (5 requests/minute per path/IP).
- HTTP logging records only request method, path, response status and duration.
- Unexpected non-Development faults use the shared neutral Error view and HTTP 500.
- Event lifecycle, registration and cancellation mutations coordinate through a shared SQL Server Event-row lock protocol.
- Privileged role and Administrator cancellation actions emit structured security-event metadata.

## Release and deployment

Publish with Release configuration:

```powershell
dotnet publish .\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
```

Use the deployment SOP and verify the migration target before promotion. An approved Azure host, migration identity and live database are not assumed by this repository.
