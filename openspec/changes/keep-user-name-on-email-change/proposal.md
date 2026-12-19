## Why

Confirming an email change sets the user name to the new address (#135). Accounts whose user name is not their email, e.g. created by an administrator, lose their user name: "ben" can no longer sign in as "ben", and lists and the event log show the new address.

## What Changes

- Confirming a new email keeps the user name.
- Exception: a user name equal to the old email (case-insensitive), as after self-registration, becomes the new email. Otherwise the old address would stay visible as user name and blocked for registration.
- An address used by another account as user name is rejected like one used as email. Sign-in accepts user name or email, so the address must not name two accounts.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `local-accounts`: new requirement "User name on email change"; "Change email and password" rejects addresses used as user name.

## Impact

- `ConfirmEmailChange.razor`.
- `AccountPagesTests`, acceptance bindings in `LocalAccountsSteps`.
