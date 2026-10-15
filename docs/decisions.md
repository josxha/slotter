# Technical Decisions

Log of technical decisions made during implementation. Newest at the bottom. Do not edit past entries; add a new entry that supersedes them.

Format:

```
## NNN – Title
- Date: YYYY-MM-DD
- Status: Accepted | Superseded by NNN
- Context: why a decision was needed
- Decision: what was chosen
- Consequences: trade-offs, follow-ups
```

---

## 001 – Blazor Web App with Interactive Server rendering
- Date: 2026-10-14
- Status: Accepted
- Context: Need a .NET web UI with minimal client-side complexity.
- Decision: Blazor Web App on .NET 10 with Interactive Server render mode.
- Consequences: UI state lives on the server over a SignalR circuit; requires a persistent connection per user.

## 002 – ASP.NET Core Identity for authentication
- Date: 2026-10-14
- Status: Accepted
- Context: Users need accounts and sign-in.
- Decision: Built-in Identity with the generated Razor account components, confirmed accounts required, passkeys enabled (schema version 3).
- Consequences: Email sending is a no-op (`IdentityNoOpEmailSender`) until a real sender is configured.

## 003 – EF Core with SQLite
- Date: 2026-10-14
- Status: Accepted
- Context: Need persistence with zero infrastructure for development.
- Decision: EF Core with SQLite (`Data/app.db`), schema managed by migrations.
- Consequences: Single-file database; revisit before multi-instance deployment.
