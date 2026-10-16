# Technical Decisions

Log of technical decisions made during implementation. Newest at the bottom. Do not edit past entries; add a new entry that supersedes them.

Format:

```
## NNN – Title
- Date: YYYY-MM-DD
- Status: Accepted | Superseded by NNN
- Context: why a decision was needed
- Decision: what was chosen
- Consequences: trade-offs, follow-ups
```

---

## 001 – Blazor Web App with Interactive Server rendering
- Date: 2026-10-14
- Status: Accepted
- Context: Need a .NET web UI with minimal client-side complexity.
- Decision: Blazor Web App on .NET 10 with Interactive Server render mode.
- Consequences: UI state lives on the server over a SignalR circuit; requires a persistent connection per user.

## 002 – ASP.NET Core Identity for authentication
- Date: 2026-10-14
- Status: Accepted
- Context: Users need accounts and sign-in.
- Decision: Built-in Identity with the generated Razor account components, confirmed accounts required, passkeys enabled (schema version 3).
- Consequences: Email sending is a no-op (`IdentityNoOpEmailSender`) until a real sender is configured.

## 003 – EF Core with SQLite
- Date: 2026-10-14
- Status: Accepted
- Context: Need persistence with zero infrastructure for development.
- Decision: EF Core with SQLite (`Data/app.db`), schema managed by migrations.
- Consequences: Single-file database; revisit before multi-instance deployment.

## 004 – MudBlazor as UI library
- Date: 2026-10-15
- Status: Accepted
- Context: The template's Bootstrap styling gives no component library; we want consistent Material components. (Spec 001)
- Decision: MudBlazor 9.11.0 replaces Bootstrap entirely. MudBlazor components are used first; custom components only when nothing fits. `Extensions.MudBlazor.StaticInput` provides form inputs for static SSR pages, `MudBlazor.Translations` the German texts of MudBlazor's built-in components. No Google Fonts link (privacy); MudBlazor's font stack falls back to system fonts.
- Consequences: Bootstrap files and classes removed; Identity pages rewritten with MudBlazor markup.

## 005 – Global Interactive Server rendering, Identity pages static SSR
- Date: 2026-10-15
- Status: Accepted
- Context: MudBlazor's layout (drawer, popovers) needs an interactive layout, but Identity pages need `HttpContext` to sign in.
- Decision: `Routes`/`HeadOutlet` render with `InteractiveServer` unless the page has `[ExcludeFromInteractiveRouting]` (all `/account` pages and `/error`). Layout parts that also render statically (drawer toggle, language switcher, logout) work without interactivity.
- Consequences: Account pages use `MudStatic*` components and plain form posts.

## 006 – Lowercase kebab-case URL paths
- Date: 2026-10-15
- Status: Accepted
- Context: Consistent, shareable URLs.
- Decision: All route templates, links, redirects and endpoints use lowercase kebab-case (`/account/forgot-password`). Identity cookie paths are set explicitly; `RouteOptions.LowercaseUrls = true`. Query parameter names are unchanged.
- Consequences: Routing stays case-insensitive, so old mixed-case links still resolve.

## 007 – Localization with shared resx, cookie + Accept-Language
- Date: 2026-10-15
- Status: Accepted
- Context: The UI must be English (default) and German, defaulting to the browser language.
- Decision: ASP.NET Core request localization with cultures `en` (default) and `de`; providers: culture cookie, then `Accept-Language` (regional variants fall back to the parent culture). One shared resource `Resources/AppStrings(.de).resx` used via `IStringLocalizer<AppStrings>` (injected as `L` in `_Imports.razor`). Data annotations use `ValidationMessages`; Identity errors use `LocalizedIdentityErrorDescriber`. Switching happens via `GET /culture/set` (sets the cookie, local redirect only) with a full page reload.
- Consequences: Every new string needs entries in both resx files. Passkey errors raised by the browser script stay English.

## 008 – Slotter color template as MudBlazor theme
- Date: 2026-10-15
- Status: Accepted
- Context: The app needs the Slotter brand colors and logo. (Spec 002)
- Decision: `SlotterTheme` (`Components/Layout/SlotterTheme.cs`) defines `PaletteLight`: primary #5365D9, text #343044, background/app bar/drawer #FAF8F5, surface/dividers/muted #E9E5DF, secondary/tertiary #A96F4D, success #3D8065; error/warning/info stay MudBlazor defaults. Light theme only. The app bar shows `wwwroot/images/logo.png`, the otter cropped from `docs/images/logo_with_name.png` without lettering and with a transparent background.
- Consequences: Colors are changed in one place; regenerate the logo if the source image changes.

## 009 – Passkeys removed
- Date: 2026-10-15
- Status: Accepted (supersedes the passkey part of 002)
- Context: Passkeys are not part of the product. (Spec 002)
- Decision: Remove passkey UI, browser script and endpoints; Identity schema version 2; migration `RemovePasskeys` drops `AspNetUserPasskeys`.
- Consequences: Sign-in is email/password, optional 2FA and external logins.

## 010 – Optional LDAP sign-in
- Date: 2026-10-16
- Status: Accepted
- Context: University users should sign in with their directory account (e.g. HTWG) while local accounts keep working.
- Decision: `System.DirectoryServices.Protocols` with a search-then-bind flow (`LdapAuthenticator`). All server settings live in the `Ldap` configuration section; LDAP is off unless `Ldap:Enabled` is true and `Ldap:Host` is set. On success the local account is created or its profile (name, email, phone, office, title) refreshed from the directory and its `LoginMethod` set to `Ldap` (local accounts are `Password`). If the user is not in the directory (or it is unreachable), local sign-in is tried when `FallbackToLocalWhenUserNotFound` is true. An LDAP user never takes over an existing local account of the same name.
- Consequences: LDAP accounts have no local password. Configure per environment, e.g. via user secrets or environment variables (`Ldap__Host=ldap.htwg-konstanz.de`, `Ldap__BaseDn=ou=users,dc=fh-konstanz,dc=de`, `Ldap__Filter=(objectclass=posixaccount)`, `Ldap__Enabled=true`). On Linux containers `libldap` must be installed.

## 011 – Permission-based authorization on Identity roles
- Date: 2026-10-16
- Status: Accepted
- Context: Groups need assignable permissions (RBAC) without hard-coding role names. (Spec 003)
- Decision: Identity roles (`AddRoles<IdentityRole>`) group permissions from a code-defined catalog (`Authorization/Permissions.cs`) stored in `Permissions` and `RolePermissions` (composite key `RoleId, PermissionId`). Pages and operations require policies named `Permission:<name>`, built on demand by `PermissionPolicyProvider` and checked by `PermissionAuthorizationHandler`; `IPermissionService` reads the user's roles and permissions from the database on every check, with a short-lived context from `IDbContextFactory` (registered via `AddDbContextFactory`, which also keeps the scoped context for Identity). No caching yet; if added, it must be invalidated when assignments change.
- Consequences: Permission changes apply on the next check without signing in again. New permissions need a catalog entry and two resource keys (`Permission_<Name>`, `Permission_<Name>_Description`), but no migration. Database stays SQLite; PostgreSQL would be a separate decision.

## 012 – Admin role and RBAC seeding at startup
- Date: 2026-10-16
- Status: Accepted
- Context: On first start the database needs default roles (owner: currently only `Admin` with all permissions), and someone must hold `Admin`.
- Decision: `RbacSeeder` runs on every start: it adds new catalog permissions and removes ones no longer in code (with their assignments), ensures the `Admin` role holds every permission, and adds users listed in `Rbac:AdminUsers` (user name or email) to `Admin`. It never removes users from roles and is skipped with a warning while migrations are pending. `Admin` cannot be renamed, changed or deleted.
- Consequences: A configured admin who registers after startup gets the role on the next restart. Renaming a permission in code drops its assignments.

## 013 – Role administration rules and audit log
- Date: 2026-10-16
- Status: Accepted
- Context: Managing roles must not let anyone grant themselves more rights, and access-control changes must be auditable.
- Decision: `/admin/roles` requires `Roles.Manage`; `RoleManagementService` re-checks it on every operation and lets a caller add or remove only permissions they hold. Every change is logged as a structured `Audit:` entry (actor, action, role, details).
- Consequences: A persistent audit table and user-role assignment UI are follow-up milestones.
