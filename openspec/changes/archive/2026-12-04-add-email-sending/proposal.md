# Proposal

## Why

Slotter cannot send email. Identity uses `IdentityNoOpEmailSender`: registration shows the confirmation link on the page instead of mailing it, and "forgot password" sends nothing. Local user management needs to send invitations, and bookings will need confirmations later. The legacy system (Booked Scheduler) sent HTML mail synchronously through PHPMailer (mail, SMTP or sendmail), configured in a server file, and only logged failures.

## What Changes

- **Email delivery** over SMTP with MailKit. Settings in section `Email` of `appsettings.json`: enabled flag, host, port, transport security (none, STARTTLS, implicit TLS/SSL), optional user name and password, sender address and name, timeout. New instance-wide setting `App:PublicUrl`; all links in emails use it.
- **Sending API** `IEmailService` for all features: one recipient, subject, HTML and plain-text body. Returns success or failure, never throws for delivery errors.
- **Failure handling**: a failed delivery is logged and recorded as event `Email.DeliveryFailed` (Error) in the event log. The triggering operation still succeeds. No retry, no queue.
- **Account emails** from localized templates (English, German), sent in the current UI culture: confirm email address (registration, resend, email change), password reset link, invitation for an account created by an administrator (with set-password link or, if the administrator set a password, a sign-in link).
- **Registration**: with email enabled, the confirmation link is mailed and no longer shown on the page. With email disabled, the link stays on the page only in the Development environment; elsewhere startup warns.
- **Mailpit** in `compose.yaml` (test operation) as mail server; the Slotter container sends to it.
- Out of scope: booking emails and reminders (no bookings yet), calendar attachments, templates editable in the UI (P2), admin notification on registration, per-user language preference, outbox/retry.

## Capabilities

### New Capabilities
- `email-delivery`: SMTP configuration, sending API, failure handling, development mail server.
- `account-emails`: Templates and triggers for account emails (confirmation, password reset, invitation).

### Modified Capabilities

None. Registration and the account pages exist only as generated Identity code without a spec.

## Impact

- New folder `Slotter/Email`: `EmailOptions`, `SmtpSecurity`, `EmailMessage`, `IEmailService`/`SmtpEmailService`, `IAccountEmailSender`/`AccountEmailSender` (also implements `IEmailSender<ApplicationUser>`), template rendering.
- Removed: `IdentityNoOpEmailSender`; `RegisterConfirmation.razor` checks `Email:Enabled` instead.
- Account pages (`Register`, `ResendEmailConfirmation`, `ForgotPassword`, `Manage/Email`, `ExternalLogin`) pass raw links; encoding moves into the templates.
- New dependency: `MailKit`. Test dependency: `SmtpServer` (in-process SMTP server).
- Configuration: `Email` section and `App:PublicUrl`, validated on start.
- `compose.yaml`: service `mailpit`; Slotter environment for it. `compose.yaml` is for test operation.
- `EventTypes.Email.DeliveryFailed` emitted; new detail keys.
- resx strings (en, de) for email templates.
- `docs/development/decisions.md`: new entry. `AGENTS.md`: rule for sending email.
- Tests in `Slotter.Tests`.
- Parallel changes: local user management calls `IAccountEmailSender.SendInvitationAsync`; possible conflicts in resx files, `Program.cs` and decision numbering.
