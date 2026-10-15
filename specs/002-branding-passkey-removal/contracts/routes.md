# Route contract changes

## Removed

| Method | Path | Was used for |
|---|---|---|
| GET | `/account/manage/passkeys` | Passkey management page |
| GET/POST | `/account/manage/rename-passkey/{id}` | Rename a passkey |
| POST | `/account/passkey-creation-options` | WebAuthn creation options (browser script) |
| POST | `/account/passkey-request-options` | WebAuthn request options (browser script) |

Requests to removed pages return the not-found page (404). POSTs to removed endpoints return 400, like any
unknown POST: the 404 is re-executed as the not-found page, which rejects POSTs without an antiforgery token.

## Added

| Method | Path | Purpose |
|---|---|---|
| GET | `/images/logo.png` | Otter logo (static asset) |
