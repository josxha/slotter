# Tasks

## 1. Service

- [ ] 1.1 Add `Permissions.ManageUsers` to the catalog with resx keys (en, de); verify `PermissionTests` cover the new policy
- [ ] 1.2 Add `Slotter/Users/UserAdminService`, `UserResult`, issue codes, `IUserDeletionParticipant`; register in `Program.cs`; implement list, get, create (with/without password, roles, invitation), update; verify with tests: create with password, without password (no hash, invitation link to `/account/reset-password`), duplicate user name/email, weak password, LDAP account read-only, permission missing
- [ ] 1.3 Implement set password and send set-password email; verify with tests: old password invalid after set, set-password email keeps old password, non-password accounts rejected, no password in email or event
- [ ] 1.4 Caller-transaction handling in `SlotterUserManager.DeleteAsync`; implement delete with participants; verify with tests: own account rejected, last administrator rejected, participant called with choice, participant failure keeps account
- [ ] 1.5 Protection rules for `Administrator` members and role assignment through `RoleService`; verify with tests: non-administrator cannot change/delete/set password of administrator, roles rejected without `ManageRoles`
- [ ] 1.6 Event types `AccountChanged`, `PasswordSetByAdmin`, `SetPasswordEmailSent`, detail keys, resx templates (en, de); verify with event assertions and the resx key test

## 2. UI

- [ ] 2.1 Add `/users` list with search and paging, nav entry in `AdminNavGroup`; verify manually: list, search, entry hidden without permission, access denied page
- [ ] 2.2 Add create/edit form with role checkboxes (only with `ManageRoles`), password hint/notify checkbox, read-only mode for LDAP and protected accounts, email result messages; verify manually with Mailpit or SMTP sink
- [ ] 2.3 Add set-password dialog, send set-password action, delete dialog with owned-data choice; verify manually including German UI
- [ ] 2.4 Add resx strings for all texts (en, de)

## 3. Integration

- [ ] 3.1 Decision entry in `docs/decisions.md`; update `AGENTS.md` if a new convention arises
- [ ] 3.2 Run `dotnet test` and verify all tests pass
