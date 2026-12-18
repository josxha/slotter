## Context

ASP.NET Core Identity runs the password validators in `UserManager.CreateAsync(user, password)` and `ResetPasswordAsync`. `UserAdminService` uses both for administrator actions, so the rules apply there today. Self-service pages (registration, reset, change, set) also go through these methods and must keep the rules.

## Goals / Non-Goals

**Goals:** administrator create-with-password and set-password skip the password validators; everything else keeps them.

**Non-Goals:** changing the rules themselves; forcing the user to change the password at next sign-in.

## Decisions

- `SlotterUserManager` gets `SetPasswordWithoutRulesAsync(user, password)`: hashes with the configured `PasswordHasher`, stores the hash and updates the security stamp, so existing sessions and reset links end as with `ResetPasswordAsync`. Alternative: removing the validators from the scoped `UserManager` — rejected, it would affect other calls in the same scope.
- Create with password: `CreateAsync(user)` (no password) then `SetPasswordWithoutRulesAsync` in the existing transaction. Keeps the first-account and event logic of `SlotterUserManager.CreateAsync`.
- Empty passwords stay rejected (`PasswordRequired`), as today.

## Risks / Trade-offs

- Weak passwords set by administrators stay valid until the user changes them → accepted by the maintainer; the hint in the form already says to pass the password on.
