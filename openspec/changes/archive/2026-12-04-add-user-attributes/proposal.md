# Proposal

## Why

Accounts carry office, title and phone, which no booking rule uses. Operators need other, deployment-specific data instead, for example a student number. Which fields exist and whether users may edit them differs per instance.

## What Changes

- **BREAKING** Remove office, title and phone from accounts: user management, profile page, LDAP sync and LDAP attribute mapping. Columns `Office` and `Title` are dropped; stored phone numbers are cleared. Accounts keep user name, email, first name and last name.
- **Custom attributes** defined in configuration (`Users:Attributes`): key, label (en, de), required, editable by the user, maximum length.
- **Values** per account, edited in the user form by holders of "manage users" and on the profile page by the user if the attribute is editable by the user.
- **Registration** shows attributes editable by the user; required ones are required.
- **Directory sources**: LDAP fills attributes from mapped directory attributes (`Ldap:AttributeMapping:Attributes`). Values from a source are read-only for everyone and overwritten on sign-in. OIDC uses the same mechanism in its own change.
- **Search** in the user list matches attribute values.
- **Personal data download** contains attribute values.
- Out of scope: defining attributes in the UI, attribute types other than text, attributes visible to other users.

## Capabilities

### New Capabilities
- `user-attributes`: Attribute definitions, values, who edits them, directory sources, validation, events.

### Modified Capabilities
- `user-management`: "Create a local account" and "Change an account" without office, title and phone, with attributes.
- `user-management-ui`: "Create form" without office, title and phone, with attributes.

## Impact

- New: `Slotter/Users/UserAttributes*` (options, catalog, store), table `UserAttributeValues`, migration `AddUserAttributes` (also drops `Office`, `Title`, clears `PhoneNumber`).
- Changed: `ApplicationUser`, `UserAdminService`, `UserEdit.razor`, `UserList.razor`, `Register.razor`, `Manage/Index.razor`, `PersonalData` download, `LdapAuthenticator`, `LdapUserSync`, `LdapOptions`.
- Configuration: new section `Users`, `Ldap:AttributeMapping` loses `PhoneNumber`, `Office`, `Title` and gains `Attributes`.
- Ships with `add-user-management` in the same pull request. The OIDC change maps claims to attributes through the same catalog.
- Docs: `docs/operations/configuration.md`, `docs/user-guide/users.md`, decision log.
