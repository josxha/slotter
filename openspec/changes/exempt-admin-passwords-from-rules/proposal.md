## Why

Administrators who set a password for a local account are held to the password rules. They cannot hand out a simple temporary password, e.g. at a desk, which the user then changes. The rules protect passwords that users choose; a password set by an administrator is a hand-over and is replaced by the user.

## What Changes

- Creating a local account with a password and "Set password" by an administrator accept any non-empty password.
- Passwords that users set themselves (registration, reset, change, set, invitation link) keep the password rules.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `local-accounts`: requirement "Password rules" applies only to passwords that users set themselves.
- `user-management`: requirements "Account field validation" and "Set password by an administrator" no longer apply the password rules; scenario "Weak password" now expects the account to be created; "Set password by an administrator" gets scenario "Simple password".

## Impact

- `Slotter/Users/UserAdminService.cs` (`CreateAsync`, `SetPasswordAsync`) and `Slotter/Authorization/SlotterUserManager.cs`.
- Tests in `Slotter.Tests` and acceptance step bindings for the changed scenarios.
- `docs/features/` user management page, if it mentions the rules for administrators.
