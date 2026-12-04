# Design

## Context

- `ApplicationUser` has `FirstName`, `LastName`, `Office`, `Title`; Identity's `PhoneNumber` is used for phone.
- LDAP sync (`LdapUserSync`) overwrites first name, last name, email, phone, office and title on every sign-in, mapped by `Ldap:AttributeMapping`.
- User management (`UserAdminService`, `UserEdit.razor`) and the profile page (`Manage/Index.razor`) edit these fields.

## Goals / Non-Goals

Goals: remove unused fields; let operators define text attributes per instance; fill them from LDAP or OIDC.
Non-goals: attribute editor in the UI, typed attributes (date, number, choice), attributes shown to other users or used in booking rules.

## Decisions

### D1 Remove office, title, phone
Migration drops `AspNetUsers.Office` and `AspNetUsers.Title` and sets `PhoneNumber` to null. The Identity column `PhoneNumber` stays (part of `IdentityUser`). No data migration into attributes: the target keys are instance-specific. Release notes tell operators to export values first if needed.

### D2 Definitions in configuration
Section `Users:Attributes`, a list of:

| Key | Meaning |
|---|---|
| `Key` | Identifier, `^[a-z][a-z0-9-]{0,63}$`, unique. Stored with values. |
| `Label` | Display name, used when no language-specific label exists. |
| `Labels` | Optional map culture → label, e.g. `{ "de": "Matrikelnummer" }`. |
| `Required` | Value must not be empty when the attribute is editable in the form. Default false. |
| `EditableByUser` | User edits the own value on the profile page and at registration. Default false. |
| `MaxLength` | 1–1024, default 256. |

Validated on start (`ValidateOnStart`): key format, unique keys, label present. Alternative: definitions in the database with an admin page. Rejected for now: attributes change rarely and are part of the deployment; configuration keeps them versioned with the instance.

### D3 Storage
Table `UserAttributeValues (UserId, Key, Value)`, primary key `(UserId, Key)`, foreign key to `AspNetUsers` with cascade delete, `Value` max 1024. Empty values are not stored. Values of keys no longer defined stay in the table and are not shown; re-adding the definition shows them again. Alternative: JSON column on `AspNetUsers`. Rejected: search by value needs a query on single values.

### D4 Catalog and store
- `UserAttributeCatalog` (singleton, from options): definitions in order, label for the current UI culture (`UserAttributeDefinition.LabelFor`), `Find(key)`, `IsSourced(method, key)`. Pure, unit-tested.
- `UserAttributeStore` (static): `GetAsync(db, catalog, userId)`, `Validate(catalog, values, requiredKeys, partial)`, `ApplyAsync(db, userId, values)` (removes empty values, returns changed keys; the caller saves). Used by `UserAdminService`, `UserProfileService` (profile page, registration) and directory sync.
- `IUserAttributeSource` (registered per sign-in method): `LoginMethod Method`, `IReadOnlySet<string> Keys`. `UserAttributeCatalog.IsSourced(user, key)` is true if a source for `user.LoginMethod` lists the key. Sourced values are read-only in every form, regardless of `EditableByUser`; sync overwrites them on sign-in, an empty source value clears them. LDAP registers a source from `Ldap:AttributeMapping:Attributes`; the OIDC change registers one from `Oidc:ClaimMapping:Attributes`. Unknown keys in a mapping fail start validation.

### D5 Who edits
- "Manage users": all attributes that are not sourced, on every account the actor may change the profile of (`user-management` scope rules; attributes are profile fields, no subset check).
- The user: attributes with `EditableByUser` that are not sourced, on the profile page and at registration.
- Required attributes are enforced only where the attribute is editable by the current editor, so an admin form does not block on a value only the directory provides.

### D6 Events and personal data
- Changes through user management are part of `AccountChanged`; `Fields` lists `attr:<key>` for changed attributes.
- Changes by the user on the profile page are recorded as `AccountChanged` with the user as actor.
- Sync changes are not recorded (same as other synced fields).
- The personal data download includes all stored values with their key.

### D7 Search
`UserSearch` also matches attribute values (`Contains`, case-insensitive like the other fields), so a student number finds the account.

## Risks / Trade-offs

- Dropping office and title loses data on existing instances → Documented in the decision log and release notes.
- Labels from configuration are not in resx → Allowed exception to the resx rule; documented in AGENTS.md.
- Required attributes are not checked for existing accounts until their form or profile is saved → The user list does not flag missing values; a user manager who saves the form of such an account must enter the value first. Acceptable for text attributes.

## Migration Plan

1. Deploy with `Users:Attributes` and the LDAP mapping updated.
2. Migration runs at startup (decision 015).
3. Rollback: the old version needs the dropped columns; restore the database backup.
