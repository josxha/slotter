# Accounts and sign-in

An instance offers up to three ways to sign in. The sign-in page shows only those the operator has set up ([Configuration](../get-started/configuration.md)).

![Sign-in page with a local account](../images/screenshots/sign-in.png){ .screenshot width="400" }

| Method | Account created | Profile and password managed in |
|---|---|---|
| Local account | By registering and confirming the email address, or by an invitation from an administrator | Slotter |
| LDAP | On the first sign-in with directory user name and password | The directory |
| Organization account (OpenID Connect) | On the first sign-in through the provider button | The sign-in provider |

## Local account

- Register and confirm your email address with the link sent to it. Operators can turn registration or local sign-in off, e.g. when everyone signs in through the organization.
- **Forgot your password?** sends a link to set a new one.
- Emails that anyone can request without signing in (password reset, a new confirmation link, a notice that someone tried to register with your address) reach an account at most once per hour each, so nobody can flood your inbox through Slotter.
- On **Profile** in the account menu you change your name, email address and password and set up two-factor authentication.

## Directory and organization accounts

With LDAP you sign in with your directory user name and password; with an organization account through the provider button. Name and email address come from the directory or provider and are updated on every sign-in. Passwords and two-factor authentication are managed there, not in Slotter.

If the organization account is the only way to sign in, **Log in** leads straight to the provider. **Log out** signs you out of Slotter only, not of the provider.

An email address belongs to at most one account, across all sign-in methods.

## Legal notice, privacy policy and terms of use

Operators can publish a legal notice, a privacy policy and terms of use. They are linked in the account menu on every page and on the sign-in and registration pages. If terms of use or a privacy policy are set, a new account accepts the terms and confirms the privacy policy with checkboxes before it is created: when registering, when setting the password from an invitation, and on the first sign-in with LDAP or an organization account. Existing accounts are not asked.

## First administrator

On a new installation, the first account becomes administrator. Create it yourself before others can register.

## Rules

[Local accounts spec](https://github.com/josxha/slotter/blob/main/openspec/specs/local-accounts/spec.md), [LDAP sign-in spec](https://github.com/josxha/slotter/blob/main/openspec/specs/ldap-sign-in/spec.md), [OIDC sign-in spec](https://github.com/josxha/slotter/blob/main/openspec/specs/oidc-sign-in/spec.md), [legal documents spec](https://github.com/josxha/slotter/blob/main/openspec/specs/legal-documents/spec.md), [limit of account emails](https://github.com/josxha/slotter/blob/main/openspec/changes/limit-visitor-requested-emails/specs/account-emails/spec.md).
