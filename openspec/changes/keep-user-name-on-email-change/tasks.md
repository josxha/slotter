## 1. Confirmation page

- [x] 1.1 Keep the user name on confirmation unless it equals the old email; save user name and email together
- [x] 1.2 Reject an address that another account uses as user name; remove `ConfirmEmailChange_UserNameError`
- [x] 1.3 Tests in `AccountPagesTests` (user name kept, user name follows, address used as user name); verified by the bindings for "User name stays", "User name follows the email" and "Address used as a user name"

## 2. Docs

- [x] 2.1 `docs/features/sign-in.md`: changing the email keeps the user name
