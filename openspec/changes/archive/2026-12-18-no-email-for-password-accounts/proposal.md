## Why

`user-management` says that no email is sent when an administrator creates an account with a password. `account-emails` describes an invitation for that case with a link to the sign-in page. Both cannot hold. The app follows `user-management`: it sends no email, and the invitation template for accounts with a password is never used.

## What Changes

- The invitation email is sent only for accounts created without a password; it always has a set-password link.
- Scenario "Account with password" is removed.
- The unused email type for accounts with a password and its texts are removed.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

`account-emails`: requirement "Invitation email" is replaced by "Invitation email for accounts without password"; scenario "Account with password" is removed.

## Impact

- `Slotter/Email`: email type `InvitationWithPassword`, its resx keys and the branch in `AccountEmailSender.SendInvitationAsync` are removed.
- No change for users: the app already sends no email in this case.
