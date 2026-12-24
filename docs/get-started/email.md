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
| `FromName` | | Sender display name. Empty: the instance name `App:Name`. |
| `TimeoutSeconds` | `30` | Limit for one message (1–300). |

Links in emails use the instance URL `App:PublicUrl` (e.g. `https://slotter.example.org/`), never the request host. It is required when email is enabled.

Emails that visitors can request without signing in (password reset, new confirmation link, registration attempt notice) are sent at most once per account, kind and hour; further requests show the same page and send nothing ([decision 054](../development/decisions.md#054-hourly-limit-of-visitor-requested-account-emails-kept-in-memory)).

Failed deliveries appear in the [event log](../features/event-log.md) (category Email). Subject and text of each email can be changed in the web interface ([email templates](../features/email-templates.md)).

## Test with Mailpit

[Mailpit](https://mailpit.axllent.org/) catches email instead of delivering it. `docker compose up` in a checkout of Slotter starts it next to Slotter (see [Try it locally](index.md#try-it-locally)); sent email is visible at http://localhost:8025.
