# CEMS Recovery and Incident Response

## Outage runbook

### Symptoms

- HTTP 500 or generic Error page
- SQL connection failure
- Migration mismatch
- Public catalog unavailable

### Safe first checks

1. Confirm the current artifact commit and environment.
2. Confirm the database identity without printing the connection string or password.
3. Inspect restricted startup and HTTP logs for status, path and trace ID.
4. Check migration history and application startup compatibility.
5. Confirm TLS, firewall, SQL target and runtime principal availability.

Do not weaken SQL privileges or expose credentials while diagnosing.

## Restore procedure

1. DBA or backup operator approves the restore target and recovery point.
2. Restore to a separate isolated database; never restore over an unknown live target without approval.
3. Verify `__EFMigrationsHistory` and table relationships.
4. Recheck representative Events, Registrations, Identity users/roles and Categories.
5. Record RPO and RTO decisions and update the production control register.

A release-binary rollback does not undo destructive database changes.

## Privileged-account incident playbook

### Trigger

An Administrator unexpectedly grants itself Organizer membership and opens a foreign Event roster.

### Initial response

1. Preserve actor ID, target ID, UTC time and trace ID in restricted audit storage.
2. Notify the application, identity/security and privacy owners.
3. Disable or contain the compromised session/account according to institutional policy.
4. Revoke unexpected role grants and review other role changes.
5. Review credential/key exposure, deployment and database audit access.
6. Preserve limited evidence; do not copy participant roster rows into tickets or screenshots.

### Recovery

- Restore only the approved role state.
- Invalidate affected sessions and require approved sign-in.
- Verify owned Event and registration rows were not altered.
- Recheck Administrator and Organizer routes.
- Record containment, disclosure decision, restoration and post-incident review.

## Readiness decisions

- RPO: institution owner pending approval.
- RTO: institution owner pending approval.
- Restore authority: DBA/backup operator pending approval.
- Incident escalation: security/operations/privacy owner pending approval.
