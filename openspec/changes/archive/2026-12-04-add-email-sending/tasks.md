# Tasks

## 1. Delivery

- [x] 1.1 Add `Slotter/Email`: `EmailOptions`, `SmtpSecurity`, `EmailMessage`, `EmailRecipient`, `EmailTypes`; bind and validate in `AddAppSettings`; add `Email` section to `appsettings.json`; verify with option validation tests
- [x] 1.2 Add MailKit; implement `IEmailService`/`SmtpEmailService` (security mapping, optional auth, timeout, disabled mode, failure logging and `Email.DeliveryFailed` event with detail keys `EmailType`, `Reason`); verify with tests against an in-process SMTP server

## 2. Account emails

- [x] 2.1 Implement `EmailTemplateRenderer` and resx templates (en, de) for `ConfirmEmail`, `PasswordReset`, `PasswordResetCode`, `Invitation` (with and without set-password link); verify with renderer tests (culture, encoding, text part)
- [x] 2.2 Implement `AccountEmailSender` (`IEmailSender<ApplicationUser>`, `IAccountEmailSender`); register in `Program.cs`; delete `IdentityNoOpEmailSender`; verify with sender tests
- [x] 2.3 Account pages pass raw links; `RegisterConfirmation` decides by `Email:Enabled`; verify manually against a local SMTP sink: register, confirm, forgot password, German mail, delivery failure in the event log

## 3. Development and docs

- [x] 3.1 Add Mailpit to `compose.yaml`; verify `docker compose config`; registration mail checked against a local SMTP sink (Docker not available in the build environment)
- [x] 3.2 Add decision entry to `docs/development/decisions.md`; document `Email` settings and Mailpit; add `AGENTS.md` rule (send email only through `IEmailService`/`IAccountEmailSender`, templates in resx)

## 4. Code review

- [x] 4.1 Links from instance URL `App:PublicUrl` (no Host header), confirmation link only in Development plus startup warning, Mailpit stays in `compose.yaml` (test operation), validate `Security`, STARTTLS-not-offered test, success log at Debug; verify with tests

## 5. Integration

- [x] 5.1 Run `dotnet test` and verify all tests pass
