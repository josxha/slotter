## 1. Email

- [x] 1.1 Remove email type `InvitationWithPassword`, its resx keys (en, de) and the sign-in-link branch of `AccountEmailSender.SendInvitationAsync`; the set-password link becomes required; verified by `AccountEmailTests`

## 2. Acceptance tests

- [x] 2.1 After the account-emails steps are on `main` (pull request #124), check that "Account without password" passes and no account-emails scenario about invitations is skipped
