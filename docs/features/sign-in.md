# Accounts and sign-in

An instance offers up to three ways to sign in. The sign-in page shows only the ones the operator has set up.

| Method | Account created | Profile and password managed in |
|---|---|---|
| Local account | Under **Register**, confirmed with the link in the confirmation email | Slotter |
| LDAP | On the first sign-in with directory user name and password | The directory |
| Organization account (OIDC) | On the first sign-in through the provider button | The sign-in provider |

## Local account

- Register under **Register** and confirm the address with the link in the confirmation email. An email address belongs to at most one account; registering a used address creates no account and sends its owner a notice instead. This requires email on the instance (see [Email](../get-started/email.md)). Operators can turn off registration, e.g. when everyone signs in through the organization (see [Configuration](../get-started/configuration.md#accounts)).
- **Forgot your password?** on the sign-in page sends a reset link by email.
- Invited by an administrator: open the link in the invitation email and set a password. The link is valid for one day.
- Profile, email address, password and two-factor authentication are managed on the account page (**Profile** in the account menu at the top right).
- A new email address takes effect when you open the link sent to it. Your user name stays, unless it is your old email address: then it becomes the new one. See [local-accounts](https://github.com/josxha/slotter/blob/main/openspec/specs/local-accounts/spec.md).

## Organization account (OIDC)

1. Click the provider button on the sign-in page. Its label is set by the operator.
2. Sign in at the provider.
3. You are back in Slotter and signed in. On the first sign-in, Slotter creates your account from the data the provider sends.

- User name, first name, last name, email address and attributes the operator maps (e.g. a student number) come from the provider and are updated on every sign-in. You cannot change them in Slotter.
- There is no password in Slotter. Change your password at the provider. **Forgot your password?** sends no email for these accounts.
- Two-factor authentication is set up at the provider, not in Slotter.
- If the provider is the only way to sign in, **Log in** takes you straight to the provider, without the sign-in page. **Log out** signs you out of Slotter only; your session at the provider stays (see [Configuration](../get-started/configuration.md#accounts)).
- If the sign-in page says that your user name or email address is already used by another account, an administrator has to remove or rename that account. Slotter does not merge accounts.

Exact rules: [local accounts spec](https://github.com/josxha/slotter/blob/main/openspec/specs/local-accounts/spec.md), [LDAP sign-in spec](https://github.com/josxha/slotter/blob/main/openspec/specs/ldap-sign-in/spec.md), [OIDC sign-in spec](https://github.com/josxha/slotter/blob/main/openspec/specs/oidc-sign-in/spec.md).

## LDAP

Sign in with your directory user name and password in the local sign-in form. Name and email address come from the directory and are updated on every sign-in (an email address used by another account is not taken over); you cannot change them, set a password or set up two-factor authentication in Slotter.

## First administrator

On a new installation, the first account created (local registration, first LDAP or first OIDC sign-in) becomes member of the built-in role `Administrator`. Later accounts get no role. Create the first account yourself before others can register.
