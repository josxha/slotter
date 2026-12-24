## Why

Three account emails can be triggered by anyone without signing in: the registration attempt notice, a new confirmation email and the password reset email. None of them is limited. A script can use the instance's SMTP account to flood one person's inbox.

## What Changes

- Each account gets at most one email of each of these kinds per hour: registration attempt, requested confirmation email, password reset.
- Further requests within that hour show the same page and send nothing, so the pages still do not reveal whether an address is in use.
- The confirmation email sent at registration and emails triggered by signed-in users or administrators are not limited.
- No per-client rate limit in this change (see design.md, Non-Goals).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `account-emails`: new requirement "Limit emails requested without sign-in".
- `local-accounts`: "Registration with a used email" refers to the limit.

## Impact

- `Register.razor` (used-email path), `ResendEmailConfirmation.razor`, `ForgotPassword.razor`, and a small in-memory limiter service registered in `Program.cs`.
- No schema change, no migration, no new configuration.
- Tests: unit tests for the limiter and the three pages, acceptance scenarios for the new scenarios.
