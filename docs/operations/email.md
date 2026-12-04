# Email

Slotter sends email over SMTP ([decision 018](../development/decisions.md#018-email-over-smtp-with-mailkit-synchronous-failures-in-the-event-log)). Nothing is sent until `Email:Enabled` is true.

## Settings (`Email` section)

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `false` | Send email. When false, registration shows the confirmation link on the page in Development only; other environments log a warning at startup. |
| `Host` | | SMTP server. Required when enabled. |
| `Port` | `587` | 587 for STARTTLS, 465 for implicit TLS, 25 or 1025 for plain SMTP. |
| `Security` | `StartTls` | `None` (plain), `StartTls` (upgrade, fails if not offered), `Ssl` (TLS from connect). |
| `UserName` | | Authenticate only if set. |
| `Password` | | Set through environment variable `Email__Password` in containers. |
| `FromAddress` | | Sender address. Required when enabled. |
| `FromName` | `Slotter` | Sender display name. |
| `TimeoutSeconds` | `30` | Limit for one message (1–300). |

Links in emails use the instance URL `App:PublicUrl` (e.g. `https://slotter.example.org/`), never the request host. It is required when email is enabled.

Failed deliveries appear in the [event log](../user-guide/event-log.md) (category Email).

## Development with Mailpit

`compose.yaml` is for test operation: `docker compose up` starts Slotter (http://localhost:8080) and Mailpit; mail is visible at http://localhost:8025.

For `dotnet run`, start Mailpit alone (`docker run -p 8025:8025 -p 1025:1025 axllent/mailpit:v1.34`) and add to `appsettings.Development.json`:

```json
"Email": { "Enabled": true, "Host": "localhost", "Port": 1025, "Security": "None", "FromAddress": "slotter@localhost" },
"App": { "PublicUrl": "http://localhost:5147/" }
```
