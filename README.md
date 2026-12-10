# Campus Events Management System (CEMS)

CEMS is an ASP.NET Core MVC/Razor application using Identity, EF Core, SQL Server, project-owned CSS, and xUnit authenticated HTTP/relational tests.

## Live deployment

**https://campus-events-michael-fqayd9f6aegxcjhx.westus2-01.azurewebsites.net/Events**

Hosted on Azure App Service (Windows, Free F1) with Azure SQL Database (free offer), deployed by GitHub Actions.

## Repository layout

- `CampusEvents.slnx`: solution
- `CampusEvents.csproj`: application project
- `CampusEvents.Tests/`: xUnit test project
- `Controllers/`, `Models/`, `Services/`, `Views/`, `ViewModels/`: application code
- `Migrations/`: EF Core migrations
- `.github/workflows/cems-ci.yml`: CI quality gate (build, test, package)
- `.github/workflows/cems-deploy-azure.yml`: CD to Azure App Service
- `RTM.MD`: SRS requirement traceability matrix
- `docs/Project1-Traceability.md`: SRS and acceptance evidence
- `docs/Production-Readiness.md`: operational controls and owners
- `docs/Operations-SOP.md`: deployment and promotion procedure
- `docs/Recovery-and-Incident-Response.md`: outage and security response

## Prerequisites

- .NET 10 SDK. Current development SDK: 10.0.202.
- EF Core CLI 10.0.12 (`dotnet tool install --global dotnet-ef --version 10.0.12`).
- SQL Server LocalDB (Windows) for development and tests.
- Azure CLI, only for manual deployment and migrations.

## Clone, restore, build and test

```powershell
git clone https://github.com/KyloPR/Campus-Events-Project.git
cd Campus-Events-Project
dotnet restore .\CampusEvents.slnx
dotnet build .\CampusEvents.slnx -c Release --no-restore
dotnet test .\CampusEvents.Tests\CampusEvents.Tests.csproj -c Release --no-build
```

Expected result: 28 tests, 0 failed. Tests create disposable databases and never use the deployed Azure database.

## Development configuration

Use isolated SQL Server data. Configure `ConnectionStrings:DefaultConnection` through `appsettings.Development.json`, user secrets or an environment variable.

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDb;Trusted_Connection=True;MultipleActiveResultSets=true"
dotnet user-secrets set "Organizer:Email" "organizer@example.test"
dotnet user-secrets set "Organizer:Password" "<development-only-password>"
```

Development seeding is gated by the Development environment. Do not deploy Development credentials or seed accounts to Production.

## Local database and application

```powershell
dotnet ef migrations list --project .\CampusEvents.csproj --startup-project .\CampusEvents.csproj
dotnet ef database update --project .\CampusEvents.csproj --startup-project .\CampusEvents.csproj
dotnet run --project .\CampusEvents.csproj
```

## CI/CD (GitHub Actions)

| Workflow | Trigger | What it does |
|---|---|---|
| **CEMS CI** (`cems-ci.yml`) | Pull request to `main`, manual run, or called by CD | Restores and builds the solution in Release, starts SQL Server LocalDB, runs all tests (TRX evidence uploaded), publishes, zips and records the SHA-256 of the Release package |
| **CEMS Azure Deploy** (`cems-deploy-azure.yml`) | Push to `main` or manual run | Runs CEMS CI first; only if it passes, downloads that exact ZIP, verifies its SHA-256, signs in to Azure with OpenID Connect, deploys to App Service and smoke-tests `/Events` over HTTPS |

Authentication uses a user-assigned managed identity (`cems-github-deployer`) with a federated credential trusted only for the `main` branch of this repository and the **Website Contributor** role scoped to the Web App. No Azure password or publish profile is stored.

Required GitHub configuration (Settings → Secrets and variables → Actions):

- Secrets: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`
- Variables: `AZURE_WEBAPP_NAME`, `AZURE_WEBAPP_HOST` (full default host name, without `https://`)

## Manual deployment (alternative path)

```powershell
$out = "..\cems-artifacts"
dotnet publish .\CampusEvents.csproj -c Release -o "$out\Cems-Release"
tar -a -cf "$out\cems-release.zip" -C "$out\Cems-Release" .
Get-FileHash "$out\cems-release.zip" -Algorithm SHA256
az login
az account set --subscription "Azure for Students"
az webapp deploy --resource-group <resource-group> --name <web-app-name> --src-path "$out\cems-release.zip" --type zip
```

Publish output is kept outside the project folder so it is never included in a later build. Record the commit SHA (`git rev-parse HEAD`) and the ZIP SHA-256 for every release.

## Database migrations (Azure SQL)

The pipelines deploy application files only; they never change the database schema. Migrations are a separate, operator-run step:

1. Temporarily allow the operator's public IP in the Azure SQL firewall.
2. Set the connection string in an environment variable (never as a visible command argument), then apply:

   ```powershell
   $env:ConnectionStrings__DefaultConnection = "<azure-sql-connection-string>"
   dotnet ef database update --project .\CampusEvents.csproj --startup-project .\CampusEvents.csproj
   Remove-Item Env:ConnectionStrings__DefaultConnection
   ```

3. Remove the temporary firewall rule.

## Lesson 9 controls

- Account Login and Register POST endpoints use a fixed-window `account-post` limiter (5 requests/minute per path/IP).
- HTTP logging records only request method, path, response status and duration.
- Unexpected non-Development faults use the shared neutral Error view and HTTP 500.
- Event lifecycle, registration and cancellation mutations coordinate through a shared SQL Server Event-row lock protocol.
- Privileged role and Administrator cancellation actions emit structured security-event metadata.
