# User guide

## Accounts and sign-in

- Register a local account under **Register** and confirm it with the link in the confirmation email. This requires email to be set up on the instance (see [Email](../operations/email.md)).
- If the instance uses LDAP, sign in with your directory user name and password. The account is created on the first sign-in.
- Forgotten password: **Forgot your password?** on the sign-in page sends a reset link by email.
- Invited by an administrator: open the link in the invitation email and set a password. The link is valid for one day.
- Profile, email address, password and two-factor authentication are managed on the account page (your user name in the navigation).

## First administrator

On a new installation, the first account created (local registration or first LDAP sign-in) becomes member of the built-in role `Administrator`. Later accounts get no role. Create the first account yourself before others can register.

## Navigation and permissions

Management pages are grouped under **Administration** in the navigation. Each entry is shown only if one of your roles grants its permission:

| Page | Permission |
|---|---|
| [Opening hours](opening-hours.md) | Manage opening hours |
| [Resources](resources.md) | Manage resources |
| [Resource groups](resource-groups.md) | Manage resources |
| [Options](resource-options.md) | Manage resources |
| [Roles](roles.md) | Manage roles |
| [Users](users.md) | Manage users |
| [Event log](event-log.md) | View event log |

Members of `Administrator` hold every permission. Permission changes take effect without signing in again.

## Language

Switch between English and German with **EN** / **DE** in the top bar. Dates and times follow the selected language; times use 24-hour format.
