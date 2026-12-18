## 1. Implementation

- [ ] 1.1 Add `SlotterUserManager.SetPasswordWithoutRulesAsync` (hash, security stamp, update); verified by a `SlotterUserManager` test that a rule-breaking password is stored and the security stamp changes
- [ ] 1.2 Use it in `UserAdminService.SetPasswordAsync` and for create with password in `UserAdminService.CreateAsync`; verified by `UserAdminService` tests: "123" accepted on set and on create, empty password still rejected
- [ ] 1.3 Check that self-service pages still reject weak passwords; verified by the existing registration/reset tests

## 2. Acceptance tests

- [ ] 2.1 Rebind the changed "Weak password" (user-management) and bind and list "Simple password"; verified by the acceptance run in CI

## 3. Documentation

- [ ] 3.1 Update `docs/features/` user management page where it describes password rules for administrators
