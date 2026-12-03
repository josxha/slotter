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
- Context: The template's Bootstrap styling gives no component library; we want consistent Material components.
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
- Context: The app needs the Slotter brand colors and logo.
- Decision: `SlotterTheme` (`Components/Layout/SlotterTheme.cs`) defines `PaletteLight`: primary #5365D9, text #343044, background/app bar/drawer #FAF8F5, surface/dividers/muted #E9E5DF, secondary/tertiary #A96F4D, success #3D8065; error/warning/info stay MudBlazor defaults. Light theme only. The app bar shows `wwwroot/images/logo.png`, the otter cropped from `docs/images/logo_with_name.png` without lettering and with a transparent background.
- Consequences: Colors are changed in one place; regenerate the logo if the source image changes.

## 009 – Passkeys removed
- Date: 2026-10-15
- Status: Accepted (supersedes the passkey part of 002)
- Context: Passkeys are not part of the product.
- Decision: Remove passkey UI, browser script and endpoints; Identity schema version 2; migration `RemovePasskeys` drops `AspNetUserPasskeys`.
- Consequences: Sign-in is email/password, optional 2FA and external logins.

## 010 – Optional LDAP sign-in
- Date: 2026-10-16
- Status: Accepted
- Context: University users should sign in with their directory account (e.g. HTWG) while local accounts keep working.
- Decision: `System.DirectoryServices.Protocols` with a search-then-bind flow (`LdapAuthenticator`). All server settings live in the `Ldap` configuration section; LDAP is off unless `Ldap:Enabled` is true and `Ldap:Host` is set. On success the local account is created or its profile (name, email, phone, office, title) refreshed from the directory and its `LoginMethod` set to `Ldap` (local accounts are `Password`). If the user is not in the directory (or it is unreachable), local sign-in is tried when `FallbackToLocalWhenUserNotFound` is true. An LDAP user never takes over an existing local account of the same name.
- Consequences: LDAP accounts have no local password. Configure per environment, e.g. via user secrets or environment variables (`Ldap__Host=ldap.htwg-konstanz.de`, `Ldap__BaseDn=ou=users,dc=fh-konstanz,dc=de`, `Ldap__Filter=(objectclass=posixaccount)`, `Ldap__Enabled=true`). On Linux containers `libldap` must be installed.

## 011 – Opening hours as weekly windows with periods, overrides and parent
- Date: 2026-12-03
- Status: Accepted
- Context: Opening hours need several windows per day, seasonal hours, holidays and a limitation by other opening hours (e.g. lab within building hours).
- Decision: `Schedule` with base weekly windows, `SeasonalPeriod`s and `DateOverride`s (EF Core owned collections, single-column keys for SQLite). Times are minutes since midnight (0–1440, 5-minute steps) so 24:00 is representable. `OpeningHoursCalculator` derives effective hours per date: validity, then override, else seasonal period, else base hours, then intersection with the parent. Edits use an `int Version` concurrency token.
- Consequences: Resources and bookings use `OpeningHoursQueries.IsOpenAsync` (configured time zone, wall-clock windows across daylight saving changes). Windows across midnight are not supported. Names are unique by `NormalizedName` (upper-case invariant). Known limits: two concurrent saves (A limited by B, B limited by A) can both pass the cycle check; the calculator then ignores the cycle. Deleting does not check `Version`, so it can remove a schedule another user has just saved.

## 012 – Permission "Manage opening hours" via configured administrators
- Date: 2026-12-03
- Status: Superseded by 013
- Context: Changing opening hours must be restricted on the server; role management does not exist yet.
- Decision: Authorization policy `ManageOpeningHours`, granted to users whose user name is listed in `Authorization:Administrators` (local accounts: the registration email; LDAP: the directory user id). The email claim is not used: it is neither verified nor unique. Reads (`OpeningHoursQueries`) need no permission; commands (`OpeningHoursService`) take the `ClaimsPrincipal` and check the policy before every change; pages use `[Authorize]`.
- Consequences: Administrators are configured per environment (e.g. `Authorization__Administrators__0=admin@example.com`). Role management will map the policy to roles later.

## 013 – Role-based permissions on Identity roles
- Date: 2026-12-03
- Status: Accepted (supersedes 012)
- Context: Permissions must be assignable through roles (spec 002); changes must apply without a new sign-in.
- Decision: Roles are `ApplicationRole` (Identity role + `Description`, `IsSystem`); permissions are role claims of type `permission`; assignments use `AspNetUserRoles`. One policy per permission (`Authorization/Permissions.cs`); `PermissionHandler` reads the user's roles from the database on every check, so no role claims are stored in the cookie (`AddRoles` is not used). System role "Administrator" (id `administrator`, seeded by migration) holds all permissions and keeps at least one member. `AppSignInManager` adds the signing-in user to "Administrator" while it has no members; `BEGIN IMMEDIATE` transactions serialize this and the last-member check. `Authorization:Administrators` is removed. "Manage roles" grants full administration, including membership of "Administrator" (spec 002, FR-005a). Commands of `RoleService` and `OpeningHoursService` return an access-denied result instead of throwing, so a permission removed during a session shows a message; queries throw `UnauthorizedAccessException` and pages redirect to "access denied". Account self-deletion goes through `AccountDeletion` (last-administrator check and delete in one transaction). `Message` moved to `Slotter.Common` for all features.
- Consequences: One database query per permission check. After upgrading an existing installation, the first user to sign in becomes administrator; operators sign in first. User search filters in memory (SQLite folds case only for ASCII); fine up to a few thousand users. Each new feature adds its permission to `Permissions.All` and both resx files.
