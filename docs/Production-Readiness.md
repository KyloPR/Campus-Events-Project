# CEMS Production Readiness

## Operational controls

| Control ID | Owner | Environment and artifact | Check / observation | Status | Decision or next action |
| --- | --- | --- | --- | --- | --- |
| OPS-ACCOUNT | Application maintainer | Account POST endpoints and HTTP tests | Fixed-window limiter: 5 requests per minute per path/IP; 28-test suite includes allowed and 429 evidence | VERIFIED | Identity lockout remains disabled (`lockoutOnFailure: false`); replenishment timing needs manual observation. |
| OPS-HTTP-LOG | Application/host operator | HTTP logging middleware | Method, path, status and duration only | IMPLEMENTED-UNVERIFIED | Enable sink and verify redaction in Production or isolated non-Development host. |
| OPS-PRIV | Deployment operator / DBA | Runtime and migration SQL identities | Privilege matrix and live permission test pending | BLOCKED-POLICY UNDECIDED | Separate runtime and migration principals; no Azure target supplied. |
| OPS-SECRETS | Host/security owner | Environment settings, cookie, key ring and proxy | Secure cookie in Production; key ring storage pending | NOT VERIFIED | Approve persistent key-ring storage and forwarded-header topology. |
| OPS-DATA | Data/privacy owner | Participant roster and structured security events | Data inventory and redaction test | IMPLEMENTED-UNVERIFIED | Approve retention and access decisions. |
| OPS-SUPPLY | Release maintainer | NuGet packages and publish artifact | Live NuGet advisory feed checked on 2026-12-06; Release ZIP SHA-256 `A7A5B95CFF482116ED7467F44BBA9E71FDAB6B8C3FC58183A96665C4E650F31D` | INCONCLUSIVE | `System.Security.Cryptography.Pkcs` 10.0.12 remains flagged High GHSA-846f-f764-76mx and Moderate GHSA-2fmv-rv2c-59x7. Major 11.0.0 is available but not approved without framework compatibility review. |
| OPS-RECOVERY | DBA/backup operator | SOP, runbook and restore exercise | Restore or tabletop pending | NOT VERIFIED | Approve RPO/RTO and rehearsal. |

## Configuration inventory

| Asset | Development source | Production owner/source | Required review |
| --- | --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | `appsettings.Development.json` or user secrets | Hosting protected configuration | Target database, encrypted transport, least privilege |
| `Organizer:Email` and `Organizer:Password` | Development-only user secrets | No production seed credentials | Development seeding is environment-gated |
| `ASPNETCORE_ENVIRONMENT` | Local launch profile | Host configuration | Production exception handling and secure cookies |
| Application clock | `TimeProvider` | Institution clock/time-zone policy owner | Zone and DST policy pending approval |
| Identity cookie | `ConfigureApplicationCookie` | Host/application owner | HTTPS, HttpOnly, SameSite, lifetime and renewal |
| Data Protection key ring | Local developer profile | Protected persistent storage/key custodian | Survive restart and share across instances |
| SQL network/TLS | Local SQL Server | Infrastructure operator | Restrict firewall, use TLS, no TrustServerCertificate in production |

## Privilege matrix

| Authority | CEMS responsibility | Privileges that belong elsewhere |
| --- | --- | --- |
| Application runtime SQL principal | EF Core and Identity application queries/writes | Schema DDL, server administration, `db_owner`, `sa` |
| Migration/deployment principal | Apply reviewed migrations | Everyday web request processing |
| SQL instance administrator/DBA | Provision accounts, backups and restore | Use as normal application connection |
| Identity/security authority | Approve privileged application role grants | Automatic equivalence with SQL or deployment administration |
| Data/privacy owner | Approve roster access, disclosure and retention | Mere possession of a database password |

## Participant data inventory

| Data or association | Used for | Authorized audience | Exposure/retention question |
| --- | --- | --- | --- |
| `ApplicationUser.DisplayName` and `Email` | Account display and roster contact | Account holder and authorized roster viewers | Exports/screenshots/logs require named owner and retention |
| Identity role membership | Server authorization | Server components and role administrators | Who may inspect and audit grants? |
| `Event.OrganizerId` | Ownership decisions | Authorization and approved views | Do not expose in debug or operational logs unnecessarily |
| `Registration` and timestamp | Current capacity and My Registrations | Participant and authorized Organizer oversight | Privacy owner must approve post-Event retention/deletion |
| Role/cancellation actions | Privilege and lifecycle audit | Administrators and incident reviewers | Review self-grants and cross-owner cancellations |
| SQL backups/exported diagnostics | Recovery and verification | Named operators | Encryption, access, disposition and restore approval |

## Security-event schema

`occurred_at_utc | actor_user_id | action | target_type | target_id | outcome | request_or_trace_id`

Structured events should include no passwords, cookies, connection strings or participant rosters.

## Pending deployment decisions

- Approved Azure or alternate host: not supplied.
- Azure SQL target and migration authority: not supplied.
- Application time zone/DST policy: not supplied.
- RPO/RTO: institution owner not supplied.
- Data retention and roster access: institutional privacy owner not supplied.
