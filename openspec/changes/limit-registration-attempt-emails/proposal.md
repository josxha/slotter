## Why

Every registration with an address that already has an account sends a registration attempt email to the owner, without any limit. A script can use the instance's SMTP account to flood one person's inbox.

## What Changes

- The owner of a used address gets at most one registration attempt email per account and hour.
- Further attempts within that hour show the same confirmation page and send nothing, so the page still does not reveal whether the address is in use.
- No per-client rate limit on `/account/register` in this change (see design.md, Non-Goals).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `local-accounts`: "Registration with a used email" limits the attempt email to one per account and hour.

## Impact

- `Slotter/Components/Account/Pages/Register.razor` (used-email path) and a small in-memory limiter service registered in `Program.cs`.
- No schema change, no migration, no new configuration.
- Tests: unit tests for the limiter and the register page, acceptance scenarios for the new local-accounts scenarios.
