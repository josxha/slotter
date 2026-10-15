# Data Model: Branding and passkey removal

## Removed: AspNetUserPasskeys

| Field | Notes |
|---|---|
| CredentialId (PK) | Passkey credential ID |
| UserId (FK → AspNetUsers) | Owner, cascade delete |
| Data | Owned JSON data (public key, name, timestamps, …) |

Dropped by migration `RemovePasskeys` after switching Identity to schema version 2. No other
entities change.
