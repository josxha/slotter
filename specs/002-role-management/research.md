# Research: Manage Roles

## R1 – Storage of roles and permissions
- Decision: Identity tables. `ApplicationRole : IdentityRole` (+ `Description`, `IsSystem`);
  permissions as `AspNetRoleClaims` with type `permission`; assignments in `AspNetUserRoles`.
- Rationale: Tables exist already (constitution IV); cascades on user/role delete are built in.
- Alternatives: own tables (duplicate of Identity); permissions as bit mask (not extensible per
  feature).

## R2 – Effect without new sign-in (FR-007)
- Decision: `PermissionHandler` loads the permissions of the user id (`NameIdentifier` claim)
  from the database on each check; no role claims in the cookie (`AddRoles` not used).
- Rationale: Cookie claims stay stale until re-sign-in. ≤ 20 roles: one join query per check.
- Alternatives: claims + forced security stamp refresh (still delayed up to 30 min in Blazor
  circuits).

## R3 – Administrator holds all permissions
- Decision: Fixed role id `administrator`, seeded by migration (`IsSystem = true`); handler
  grants every permission for members. No permission rows stored for it.
- Rationale: Permissions added later apply automatically (FR-016).

## R4 – First administrator (FR-016)
- Decision: `AppSignInManager : SignInManager<ApplicationUser>` overrides `SignInWithClaimsAsync`
  (used by password, LDAP, 2FA and external sign-in) and calls `AdministratorBootstrap`, which
  adds the user to "Administrator" if it has no members, inside an immediate SQLite transaction.
- Rationale: One hook for all sign-in paths; immediate transaction serializes concurrent first
  sign-ins.
- Alternatives: hook in each login page (4 places, easy to miss).

## R5 – Concurrency and last administrator (FR-014, FR-015)
- Decision: Role edits compare `ConcurrencyStamp`. Membership removal and user deletion check
  remaining Administrator members inside an immediate transaction.

## R6 – User search (FR-008)
- Decision: Load id, user name, email, first and last name of all users and filter in memory with
  culture-invariant case-insensitive `Contains`; each search term must match one field, so
  "anna müller" matches first + last name.
- Rationale: SQLite `LIKE`/`lower` fold only ASCII ("Mül" ≠ "mül"); 5,000 rows are small.

## R7 – Configured administrator list
- Decision: Remove `Authorization:Administrators`, `AdministratorHandler`; decision 013 supersedes
  012. Existing installations: first sign-in after update becomes Administrator (spec Story 4, 4).
