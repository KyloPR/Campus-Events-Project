# CEMS Deployment Standard Operating Procedure

## Promotion gate

| Stage | Operator action | Required handoff |
| --- | --- | --- |
| Approve | Confirm owner, reviewer, target and change window | Release commit and approved artifact SHA-256 |
| Preflight | Verify database target, migration state, protected configuration, identities and backup decision | Configuration and privilege references |
| Change | Apply reviewed migrations with deployment principal; promote tested Release artifact | Ordered commands, environment and change record |
| Verify | Check startup, public/actor workflows, permissions and persisted rows | Smoke evidence and migration state |
| Respond | Rollback application, redeploy, recover data or escalate | Trigger, owner, evidence and communication |

## Preflight checklist

- Source commit is reviewed and committed.
- CI/test evidence is current.
- Target SQL database identity and migration history are confirmed.
- Runtime and migration identities are distinct.
- Protected configuration excludes credentials from Git and logs.
- Backup and rollback/recovery authority is confirmed.
- Host has HTTPS, restricted SQL network access and persistent Data Protection storage.

## Release commands

From the solution root:

```powershell
dotnet restore .\CampusEvents.slnx
dotnet build .\CampusEvents.slnx -c Release --no-restore
dotnet test .\CampusEvents.Tests\CampusEvents.Tests.csproj -c Release --no-build
dotnet publish .\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
```

Package and hash locally:

```powershell
Compress-Archive -Path .\artifacts\CampusEvents-Release\* -DestinationPath .\artifacts\CampusEvents-Release.zip -Force
Get-FileHash .\artifacts\CampusEvents-Release.zip -Algorithm SHA256
```

Do not deploy a database dump or migrate an unverified target.

## Migration gate

Generate and review the idempotent script:

```powershell
dotnet ef migrations script --idempotent --project .\CampusEvents.csproj --startup-project .\CampusEvents.csproj -o .\artifacts\cems-idempotent.sql
```

Apply it only to the verified target with a separately approved migration identity. Do not run `EnsureDeleted`, unconditional `EnsureCreated`, or startup migrations in Production.

## Go/no-go decision

Proceed only if the commit, artifact digest, database identity, migration gate, runtime privilege review and recovery owner are all confirmed. If the approved host or Azure SQL target is unresolved, mark the deployment `BLOCKED-HOST NOT SPECIFIED`.
