# Design

## Context

- Identity is registered with `RequireConfirmedAccount = true` and `IdentityNoOpEmailSender`. `RegisterConfirmation.razor` shows the confirmation link when the sender is the no-op type.
- Callers of `IEmailSender<ApplicationUser>`: `Register`, `ResendEmailConfirmation`, `ExternalLogin`, `ForgotPassword`, `Manage/Email`. They pass HTML-encoded links.
- Event log (UC04) exists; `EventTypes.Email.DeliveryFailed` and resx `Event_Email_DeliveryFailed` are reserved.
- Configuration sections are bound and validated in `ConfigurationExtensions.AddAppSettings`.
- No user language is stored; UI culture comes from cookie or `Accept-Language`.
- `compose.yaml` builds and runs only Slotter with a data volume.
- UC06 (local users, parallel) needs an invitation email.

## Goals / Non-Goals

**Goals:**
- One sending API for all features, including bookings later.
- Plain SMTP with the three common transport modes, configured only in `appsettings.json` or environment variables.
- Failures visible to administrators in the event log.
- Testable without a real mail server.

**Non-Goals:**
- Queue, outbox or retry.
- Templates editable in the UI (P2 "E-Mail Templates bearbeiten").
- Attachments (calendar files come with bookings).
- `sendmail`/pickup directory delivery.

## Decisions

### D1 MailKit for SMTP
`MailKit.Net.Smtp.SmtpClient`, one connection per message (connect, optional authenticate, send, disconnect).
- `SmtpSecurity.None` → `SecureSocketOptions.None`; `StartTls` → `StartTls` (fails if not offered); `Ssl` → `SslOnConnect`.
- `Timeout` = `TimeoutSeconds`; a linked `CancellationTokenSource` enforces the same limit for the connect phase.
- Server certificates are validated by the platform; no option to skip validation.
- Alternative: `System.Net.Mail.SmtpClient`. Rejected: Microsoft marks it as not recommended for new development; no implicit TLS.
- Alternative: `Auto` mode (STARTTLS when available). Rejected: silently falls back to plain text.

### D2 Synchronous send with result
`IEmailService.SendAsync(EmailMessage, CancellationToken) → Task<bool>`. Callers wait for the server (bounded by the timeout) and can show a result, e.g. "invitation could not be sent". No background queue: a lost message after a restart would be invisible; the legacy system also sent synchronously.
- Alternative: in-memory `Channel` with background sender. Rejected for now: no feedback to the caller, lost on restart. A persistent outbox can be added behind the same interface when bookings need reminders.

### D3 Failure recording
`SmtpEmailService` catches every exception except cancellation requested by the caller, logs it with `LogError`, and records `Email.DeliveryFailed` through `IEventRecorder`:
- Subject: `EventSubject.User(user)` when `EmailMessage.Recipient` carries the user, else subject type `EmailAddress` with the address as id and name.
- Details: `EmailType` (e.g. `ConfirmEmail`), `Reason` (`<ExceptionType>: <Message>`, cut to 256 characters by the recorder). MailKit messages do not contain the password.
- Actor: none (the system sends).
Successful sends are logged at Information level (type, recipient), not recorded as events.

### D4 Message model
`EmailMessage(EmailRecipient To, string Type, string Subject, string HtmlBody, string TextBody)` with `EmailRecipient(string Address, string? DisplayName, ApplicationUser? User)`. `Type` is a constant from `EmailTypes` (`ConfirmEmail`, `PasswordReset`, `Invitation`) and is used for logging and events. One recipient per message: every mail so far is personal; separate messages avoid exposing addresses.

### D5 Templates in resx
Keys per type: `Email_<Type>_Subject`, `Email_<Type>_Body` (paragraphs separated by blank lines, named placeholders such as `{Name}`, `{UserName}`), `Email_<Type>_Action` (link label). `EmailTemplateRenderer` resolves the strings in `CultureInfo.CurrentUICulture`, replaces placeholders (HTML-encoded for the HTML part), wraps paragraphs in `<p>`, adds the action as `<a href>` and a minimal inline-styled layout with the product name. The text part lists paragraphs and `<label>: <url>`. Links are passed raw; encoding happens only in the renderer (callers drop `HtmlEncoder.Default.Encode`).
- Alternative: Razor components rendered with `HtmlRenderer`. Rejected for now: more code for three short emails; resx keeps translation in one place and fits the later template editor.
- Alternative: Smarty-like files on disk (legacy). Rejected: not translatable through resx, lost in containers without a volume.

### D6 Account email sender
`AccountEmailSender` implements `IEmailSender<ApplicationUser>` (Identity callbacks: confirmation link, reset link, reset code) and `IAccountEmailSender`:
```csharp
Task<bool> SendInvitationAsync(ApplicationUser user, string email, string? setPasswordLink, CancellationToken ct = default);
```
`setPasswordLink == null` means the account has a password; the email links to `/account/login`.
All links are rebased on `Email:LinkBaseUrl`: only path and query of the link a caller passes are kept. Callers keep building links with `NavigationManager`, but a forged `Host` header (with `AllowedHosts` `*`) cannot send a token to another host (password-reset poisoning). The sender has no `NavigationManager` dependency, so it works outside components (background jobs later). The `IEmailSender<ApplicationUser>` methods return `Task` and ignore the result; failures are already recorded (D3).
- Identity's reset-code variant (`SendPasswordResetCodeAsync`, used by the Identity API endpoints) is implemented with its own template for completeness; no page uses it.

### D7 Email disabled
`Email:Enabled = false` (default) keeps development without a server working: `SmtpEmailService` returns false and logs at Information. `RegisterConfirmation.razor` shows the link only when email is disabled and the environment is Development (replaces the `is IdentityNoOpEmailSender` check); otherwise anyone could confirm an address they do not own. Outside Development, startup logs a warning when email is disabled. `IdentityNoOpEmailSender` is deleted.

### D8 Configuration
`EmailOptions` (section `Email`) bound in `AddAppSettings` with `.Validate(...)` rules applied only when `Enabled` (same pattern as `LdapOptions`): host, sender address, absolute http(s) `LinkBaseUrl`; always: defined `Security` value, port, timeout. `Password` is read like other secrets (environment variable `Email__Password` in containers). `appsettings.json` contains the section with `Enabled: false` and empty host.

### D9 Mailpit in compose
`compose.override.yaml` (merged automatically by `docker compose up`, development only) adds service `mailpit` (`axllent/mailpit:v1.34`, ports `8025:8025` UI, SMTP 1025 only on the compose network). `slotter` gets `Email__Enabled=true`, `Email__Host=mailpit`, `Email__Port=1025`, `Email__Security=None`, `Email__FromAddress=slotter@localhost`, `Email__LinkBaseUrl=http://localhost:8080/`, port `8080:8080`, and `depends_on: mailpit`. `compose.yaml` stays as the production base (`docker compose -f compose.yaml up`). For `dotnet run`, the README/docs describe starting Mailpit alone and the same settings in `appsettings.Development.json` (git-ignored).

### D10 Tests
- `SmtpEmailService` against an in-process SMTP server (NuGet `SmtpServer`) on a free local port: message accepted with both parts and configured sender; server rejects → false + event; unreachable port → false within timeout; STARTTLS not offered → false, nothing sent; disabled → no connection.
- `EmailOptions` validation per rule.
- `EmailTemplateRenderer`: German and English, HTML encoding of values, text part contains URL.
- `AccountEmailSender`: invitation with and without link, links rebased on `LinkBaseUrl` (forged host) (fake `IEmailService`).
- TLS modes are mapped in one function and tested by mapping; a real TLS handshake is not tested.

## Risks / Trade-offs

- Synchronous send delays the request by up to `TimeoutSeconds` when the server hangs → default 30 s, configurable.
- Emails use the culture of the triggering request. An administrator inviting a user sends in the administrator's language → acceptable until a user language preference exists.
- Without retry a temporary SMTP failure loses the mail → visible in the event log; the user can request the email again (resend confirmation, forgot password).
- `LinkBaseUrl` must match the public URL; a wrong value breaks all links → validated as absolute URL on start, documented.
- Successful sends are logged at Debug without recipient at higher levels; failures log the recipient (needed to act on them).
