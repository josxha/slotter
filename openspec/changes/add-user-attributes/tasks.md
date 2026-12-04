# Tasks

## 1. Remove office, title, phone

- [ ] 1.1 Remove `Office`, `Title` from `ApplicationUser`; migration `AddUserAttributes` drops the columns and clears `PhoneNumber`; verify with a migration test that the columns are gone and phone numbers are null
- [ ] 1.2 Remove the fields from `UserAdminService`, `UserEdit.razor`, profile page, `LdapAuthenticator`, `LdapUserSync`, `LdapAttributeMapping`, resx; verify existing tests pass after updating them

## 2. Attributes

- [ ] 2.1 `UserAttributeOptions` (`Users:Attributes`) with start validation, `UserAttributeCatalog`; verify with unit tests: key format, duplicate key, missing label, localized label, max length bounds
- [ ] 2.2 Table `UserAttributeValues` in migration `AddUserAttributes`, `UserAttributeStore`; verify with database tests: set, clear on empty, too long rejected, undefined keys kept but hidden, cascade delete
- [ ] 2.3 `IUserAttributeSource`, `IsSourced`; LDAP mapping `Ldap:AttributeMapping:Attributes` with validation against the catalog and sync in `LdapUserSync`; verify with tests: sync sets and clears values, unknown key fails validation, sourced values rejected in user management
- [ ] 2.4 `UserAdminService`: attribute values in create, update, get; `Fields` lists `attr:<key>`; required check; search matches values; verify with tests
- [ ] 2.5 Profile page: editable attributes with required check, read-only others, `AccountChanged` event; registration: editable attributes; personal data download includes values; verify with tests where reachable, else manually

## 3. UI and docs

- [ ] 3.1 User form: one field per attribute, read-only when sourced; verify manually including German labels
- [ ] 3.2 Resx strings (en, de) for new texts
- [ ] 3.3 Docs: `Users` and LDAP mapping tables in `docs/operations/configuration.md`, `docs/user-guide/users.md`, decision entry; AGENTS.md note that attribute labels come from configuration, not resx
- [ ] 3.4 Run `dotnet test`, `openspec validate --all --strict`, `zensical build --strict`
