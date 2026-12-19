## Context

`ConfirmEmailChange.razor` calls `ChangeEmailAsync` and then `SetUserNameAsync(user, Email)`: two saves, and the second one fails without undoing the first if the address is another account's user name. `UniqueEmailValidator` rejects addresses used as email only. Registration already treats an address used as user name or email as used.

## Decisions

- **User name follows only if it equals the old email**: compared case-insensitively before the change. Accounts created by administrators or synced from a directory keep their user name.
- **One save**: when the user name follows, set `UserName` and `NormalizedUserName` on the entity before `ChangeEmailAsync`; its update validates and stores both together. A failed token check saves nothing.
- **Address used as user name**: checked on the confirmation page with `FindByNameAsync` before the change, same message as a used email (`ConfirmEmailChange_InUse`). `DuplicateUserName` from the validators maps to the same message for concurrent saves. The email page keeps not revealing used addresses.
- `ConfirmEmailChange_UserNameError` is no longer used and is removed.

## Risks / Trade-offs

- [Accounts that chose a user name equal to their email on purpose] → treated like self-registered accounts; the user name follows the email, as before this change.
