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
- Status: Superseded by 035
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
- Context: Users of an organization should sign in with their directory account while local accounts keep working.
- Decision: `System.DirectoryServices.Protocols` with a search-then-bind flow (`LdapAuthenticator`). All server settings live in the `Ldap` configuration section; LDAP is off unless `Ldap:Enabled` is true and `Ldap:Host` is set. On success the local account is created or its profile (name, email, phone, office, title) refreshed from the directory and its `LoginMethod` set to `Ldap` (local accounts are `Password`). If the user is not in the directory (or it is unreachable), local sign-in is tried when `FallbackToLocalWhenUserNotFound` is true. An LDAP user never takes over an existing local account of the same name.
- Consequences: LDAP accounts have no local password. Configure per environment, e.g. via user secrets or environment variables (`Ldap__Host=ldap.example.org`, `Ldap__BaseDn=ou=users,dc=example,dc=org`, `Ldap__Filter=(objectclass=posixaccount)`, `Ldap__Enabled=true`). On Linux containers `libldap` must be installed.

## 011 – Opening hours model
- Date: 2026-12-03
- Status: Accepted
- Context: Resources and bookings need opening hours. Booked Scheduler models them as a gap-free 24-hour slot grid without day overrides or dependencies between schedules.
- Decision: Named schedules with open time windows per weekday (minutes 0–1440), optional validity period, date-range exceptions that replace the weekly windows (closed or own windows, no overlap), and an optional parent schedule. Effective hours = own hours ∩ parent's effective hours, computed on read. All values are wall-clock times of one installation time zone (`OpeningHours:TimeZone`, default `Europe/Berlin`). Rules live in `Slotter/OpeningHours` without EF or UI dependencies.
- Consequences: Slot length stays with resources. Changes to a parent apply to its children immediately. Child windows outside the parent's weekly windows are saved with a hint, not rejected. A schedule that is a parent cannot be deleted.

## 012 – Interim administrator role
- Date: 2026-12-03
- Status: Superseded by 014
- Context: Opening hours management needs access control before role management exists.
- Decision: Identity roles are enabled. Permissions are constants in `Slotter/Authorization/Permissions.cs`, each with an authorization policy of the same name. For now every permission requires role `Administrator`. At startup the role is created and added to the accounts listed in `Authorization:Administrators` (only added, never removed). An entry matches by user name and login method (`Ldap` by default); local password accounts also need a confirmed email. Email is not used for matching: it is not unique and a local account can claim any address.
- Consequences: Role management will map permissions to roles without changing pages. Removing an administrator requires a database change until then. The role is assigned only at startup: an account created after startup gets it after the next restart, and a signed-in user needs to sign in again to receive the role claim.

## 013 – Last write wins for opening hours edits
- Date: 2026-12-03
- Status: Accepted; partly superseded by 035
- Context: Saving a schedule replaces its windows and exceptions. There is no concurrency token.
- Decision: Concurrent edits of the same schedule are last write wins. Deleting checks dependents and deletes in one transaction; a parent assignment that slips in between is reported as "in use".
- Consequences: Two administrators editing the same schedule overwrite each other without warning. Add a concurrency token if this occurs in practice.

## 014 – Role-based access control
- Date: 2026-12-03
- Status: Accepted (supersedes 012); partly superseded by 035
- Context: Operators need to grant single management functions to staff and change administrators without configuration changes.
- Decision: Permissions are a fixed catalog in `Permissions.cs`. Roles are Identity roles assigned directly to users; a role's permissions are role claims of type `slotter:permission`. `PermissionHandler` reads permissions from the database on each check, cached per scope for 5 seconds. Built-in role `Administrator` (created by migration `SeedAdministratorRole`) holds every permission implicitly, cannot be renamed or deleted, and keeps at least one member (also on account deletion). Only administrators change its members; `ManageRoles` alone does not grant it. The first account created becomes administrator (`SlotterUserManager`); creation and deletion checks run in one transaction. SQLite `lower()`/`upper()` are replaced by Unicode-aware functions (`SqliteFunctions`) so search folds umlauts. The `Authorization:Administrators` configuration is removed. Roles on groups are deferred to the resources use case.
- Consequences: Permission changes apply without signing in again. One extra query per check and scope. On a new installation the operator must create the first account before others can register or sign in through LDAP. A first local account with a mistyped email cannot sign in and needs a database edit to recover. `ManageRoles` holders can grant themselves every catalog permission through another role. Concurrent edits of the same role are last write wins.

## 015 – Apply migrations at startup
- Date: 2026-12-03
- Status: Accepted; partly superseded by 035
- Context: Deployments of the Docker image required running `dotnet ef database update` manually.
- Decision: At startup, before serving requests, `MigrateDatabaseAsync` (`Slotter/Data`) applies pending EF Core migrations in every environment. It logs the pending migrations and failures and gives up after 5 minutes. No automatic backup.
- Consequences: Updating the image updates the schema on the next start; a failing migration stops the start. Back up `app.db` before updating: EF never migrates down, so an older image cannot run against a newer schema and restoring the backup is the only way back. EF's migration lock serialises concurrent starts. On SQLite the lock is a row in `__EFMigrationsLock`; an interrupted run (kill, OOM, reboot) leaves it behind and later starts fail with a timeout. Recovery: `DELETE FROM "__EFMigrationsLock";`, then restart. The image creates `/app/Data` writable by the app user, so it starts without a mount; mount a volume there to keep the database across containers (`compose.yaml` does).

## 016 – Event log in the database, technical log as rolling file
- Date: 2026-12-03
- Status: Accepted
- Context: Authorized users need to view and filter what happened (sign-ins, role and opening hours changes, errors) by time, user and affected object, and old entries must be deleted after a configurable time. Booked Scheduler only writes text files on the server.
- Decision: Business events go to table `EventLogEntries` through `IEventRecorder`, written with their own database context after the operation committed; recording never fails the operation. Actor and affected object are stored as name snapshots without foreign keys. Texts are localized at display time from resx templates `Event_<Category>_<Type>`. `EventLogRetentionService` deletes events older than `EventLog:RetentionDays` (default 90, 1–3650) at startup and every 24 hours. Permission `ViewEventLog` guards page `/event-log`. All other logging goes through Serilog as compact JSON to console and to the daily rolling file `Data/logs/slotter-<date>.json` (30 files kept, roll-over at 100 MB, section `Serilog`; log levels only in `Serilog:MinimumLevel`). Unhandled request exceptions are recorded by a middleware that rethrows, so the error page and the developer exception page stay unchanged. Names and detail values are cut to 256 characters.
- Consequences: Filtering uses indexed queries. Operators persist `Data/` (database and `logs/`) as a volume. Events contain user names (personal data), bounded by retention. Events of deleted users can only be found by time, not by the user filter. Exceptions inside interactive components are only in the technical log. Retention is changed in configuration, not in the UI. The entered user name of a failed sign-in is stored; if a user types the password into the user name field, it is visible to holders of `ViewEventLog` until retention deletes it. The technical log needs at most about 3 GB (30 files of 100 MB, more on days with roll-over).

## 017 – Resources and role-based booking access
- Date: 2026-12-03
- Status: Accepted
- Context: Resources need prices, a slot grid, opening hours and rules for who may book. Staff must be able to book for users who may not book themselves (prepaid bookings without a payment system).
- Decision: No user groups; RBAC roles from 014 grant booking access and self-booking per resource. "Book for others" is the permission `BookForOthers` on roles, not per resource. One currency per instance (`App:Currency`), no conversion. Rules: [resources spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resources/spec.md); rationale: [design D1–D8](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-04-add-resource-management/design.md).
- Consequences: Booking access changes apply immediately. A resource with role access and no self-booking roles can only be booked by holders of `BookForOthers`. Schedules and roles used by a resource cannot be deleted. Changing `App:Currency` relabels stored prices. The booking feature will call `ResourceService.CheckBookingAsync` and add overlap and instance checks.

## 018 – Email over SMTP with MailKit, synchronous, failures in the event log
- Date: 2026-12-04
- Status: Accepted
- Context: Registration needs to mail confirmation links, local user management needs invitations, bookings will need confirmations. Identity used a no-op sender. Operators need plain SMTP with optional TLS, configured in `appsettings.json`. The legacy system sent synchronously through PHPMailer and only logged failures.
- Decision: MailKit `SmtpClient`, one connection per message. Section `Email` (`Enabled` default false, `Host`, `Port` default 587, `Security` `None` | `StartTls` | `Ssl` (implicit TLS), `UserName`/`Password` (authenticate only if `UserName` is set), `FromAddress`, `FromName`, `TimeoutSeconds` default 30), validated on start when enabled. New instance-wide setting `App:PublicUrl` (public URL of the instance, required when email is enabled). Every mail link is rebased on it (path and query only), so the request's Host header cannot redirect tokens (password-reset poisoning). `IEmailService.SendAsync` sends immediately and returns success; delivery errors are logged and recorded as `Email.DeliveryFailed` (Error) with email type and reason, never thrown. No queue, no retry. Account emails (confirmation, password reset, invitation) render from resx templates `Email_<Type>_Subject|Body|Action` in the current UI culture, as HTML plus plain text; values are HTML-encoded by the renderer, callers pass raw links. `AccountEmailSender` implements `IEmailSender<ApplicationUser>` and `IAccountEmailSender`. With email disabled, the registration confirmation page shows the link only in Development; elsewhere startup warns. `compose.yaml` (test operation) runs Mailpit.
- Consequences: A hanging server delays the request up to `TimeoutSeconds`. A temporary failure loses the mail; users request it again (resend confirmation, forgot password). Emails use the language of the triggering request (an administrator's invitation uses the administrator's language) until a user language preference exists. `App:PublicUrl` must match the public URL; other features that need absolute links use it too. Without email outside Development, new self-registered accounts cannot be confirmed. `IEmailSender<ApplicationUser>` is now scoped. Server certificates are always validated. A persistent outbox can replace the synchronous send behind `IEmailService` when reminders need background delivery.

## 019 – User management with invitations, permission subset rule and deactivation
- Date: 2026-12-04
- Status: Accepted
- Context: Administrators need to create, edit, deactivate and delete local accounts without sending passwords by email. Holders of `ManageRoles` could grant permissions they do not hold. Deactivated users must lose access while signed in. Later features (bookings) own data that a deletion must delete or keep.
- Decision: `UserAdminService` (`Slotter/Users`) behind permission `ManageUsers` (page `/users`). An account is created either with a password (no email) or without one; the invitation email links to `/account/reset-password` with a reset token (lifetime 1 day). Roles can only be assigned, changed, deleted or their membership changed if the actor holds every permission of the role (`RoleRules.CanPassOn`); administrators hold all. The same rule guards changing user name or email, set password, set-password email, deactivate and delete of another account, because a changed email allows a takeover through "forgot password". Accounts of administrators are managed only by administrators. Role checkboxes in the user form need `ManageRoles`. Deactivation sets `AspNetUsers.IsDeactivated` and updates the security stamp; `SlotterSignInManager.CanSignInAsync` rejects deactivated users; cookie validation and Blazor circuit revalidation run every minute. Own account cannot be deactivated or deleted. The last active administrator cannot be deactivated, deleted or removed from `Administrator`; deactivated administrators do not count. Deletion calls every registered `IUserDeletionParticipant` in the deletion transaction with the chosen `deleteOwnedData` flag.
- Consequences: A deactivated user is signed out within about one minute. Each request validates the security stamp at most once per minute (one database read). Accounts with an external profile (LDAP, OIDC) keep name and email read-only. Features owning user data register an `IUserDeletionParticipant`; without one, the choice in the delete dialog has no effect.

## 020 – Configurable user attributes
- Date: 2026-12-04
- Status: Accepted
- Context: Accounts need instance-specific fields such as a student number, some editable by the user, some not. The fixed fields office, title and phone number were not needed.
- Decision: Attributes are defined in configuration (`Users:Attributes`: key, label, labels per culture, required, editable by user, max length), validated at start. Labels come from configuration, not resx. Values are stored in table `UserAttributeValues` (user, key, value; primary key user and key; cascade delete); empty values are not stored. Values of keys no longer defined stay in the table and are hidden. Sign-in providers declare the keys they deliver through `IUserAttributeSource`; these values are read-only for accounts of that provider and synced on each sign-in (LDAP: `Ldap:AttributeMapping:Attributes`). Required applies to manual entry only, not to provider values. Changes are recorded as `AccountChanged` with `attr:<key>` in the changed fields. Migration `AddUserAttributes` drops `Office` and `Title` and clears `PhoneNumber`.
- Consequences: Adding an attribute needs a configuration change and a restart, no migration. Attributes are text only; no types, choices or format rules. A newly required attribute is not checked for existing accounts until their user form or profile is saved; then a value must be entered, also for an unrelated change such as roles. Removing an attribute keeps its values in the database; no page shows them, the personal data download includes them. Search matches attribute values by substring.

## 021 – OIDC sign-in linked by subject
- Date: 2026-12-04
- Status: Accepted
- Context: Instances with a central identity provider need single sign-on without a registration step. The provider differs per deployment, so it must be configured, not coded. Matching accounts by email or user name lets anyone who registered a local account with someone else's address take over the OIDC sign-in.
- Decision: One OpenID Connect provider through `Microsoft.AspNetCore.Authentication.OpenIdConnect`, scheme `oidc`, section `Oidc` (authorization code flow, PKCE on by default, provider claim names kept). Accounts are linked only by provider and `sub` (`AspNetUserLogins`); the first sign-in creates the account (`LoginMethod.Oidc`, email confirmed) and is rejected if the user name or email belongs to another account. Profile fields are overwritten from non-empty claims on every sign-in. OIDC and LDAP accounts (`ApplicationUser.HasExternalProfile`) cannot change name, email or password in Slotter. Linking external logins from the account page is removed. Sign-in errors are passed to the login page as a code in the query string, because the status cookie is `SameSite=Strict` and may be dropped after the redirect from the provider. Two-factor setup is not offered to these accounts; MFA is the provider's job. An email with `email_verified` = false is ignored. Rules: [oidc-sign-in spec](https://github.com/josxha/slotter/blob/main/openspec/specs/oidc-sign-in/spec.md).
- Consequences: A changed or pairwise `sub` creates a second account; an administrator deletes the duplicate. A person with a local account and the same email cannot use OIDC until an administrator removes or renames the local account. No single logout at the provider. Several providers need a provider list in the configuration and a scheme per provider.

## 022 – Reusable options and self-booking as permission
- Date: 2026-12-05
- Status: Accepted
- Context: The same material is offered on several machines with one price, and some materials need a training. Self-booking was set per resource, although operators decide it per role. Long resource lists need grouping.
- Decision: Options with values replace per-resource materials. Values carry price, price mode and role access and are shared by all resources that use the option; no price per resource. Self-booking is the permission `BookResources`; `BookWithoutAccess` together with `BookForOthers` overrides resource and value access for the target user. Resource groups only order and filter. Rules: [resource-options spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-options/spec.md); rationale: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-04-add-resource-groups-and-options/design.md).
- Consequences: A machine with different material costs needs its own option. At most one assigned option per resource may replace the resource price. After the update no role holds `BookResources`. Supersedes the self-booking part of 017.

## 023 – Bookings with several resources, conflict check under write lock, reminders by polling
- Date: 2026-12-05
- Status: Accepted; partly superseded by 035, 045
- Context: Users book a machine together with a second device for the same time; partial bookings are useless. Resources have several instances. SQLite has no row locks, so two requests can both see the last free instance. Reminders must survive restarts.
- Decision: One booking holds one or more resources for one interval (all or nothing) with price snapshots. Create and change check instances inside a `BEGIN IMMEDIATE` transaction. Cancelling sets a status. Booking fields come from configuration (`Bookings:Attributes`, like decision 020). A background service polls every minute for due reminders and claims each before sending. Rules: [bookings spec](https://github.com/josxha/slotter/blob/main/openspec/specs/bookings/spec.md); details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-05-add-resource-booking/design.md).
- Consequences: All booking writes are serialized; fine for one site. Booking emails are sent synchronously after the commit; a failed reminder is not retried.

## 024 – Viewing right separate from booking for others, booking history as field snapshots, free start times computed per month
- Date: 2026-12-05
- Status: Accepted
- Context: Staff who book for others should not automatically see all bookings. Users want to see what changed in a booking. Picking free times in a form with date and time fields led to conflict messages after the fact.
- Decision: Permission `ViewBookings` lists all bookings and opens bookings of other users; `BookForOthers` no longer grants viewing. Table `BookingChanges` stores per change the changed fields as lines before and after (JSON), written in the transaction of the booking change and shown as a line diff. `/book` asks resources, duration, day and start; a pure `BookingSlots.FreeStarts` computes free starts per day with the same rules as the save check, and only free starts are offered. Rules: [bookings spec](https://github.com/josxha/slotter/blob/main/openspec/specs/bookings/spec.md), [booking UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-ui/spec.md); details: [history design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-05-add-booking-overview-and-history/design.md), [booking flow design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-05-redesign-booking-flow/design.md).
- Consequences: Roles that relied on `BookForOthers` to see bookings need `ViewBookings`. Bookings created before the history table have no "created" entry. Staff edits keep the form with exact times.

## 025 – "Any of a group" as a booking item with candidates
- Date: 2026-12-05
- Status: Accepted
- Context: Some resources of a group are interchangeable (e.g. 3D printers). Users want a free time first and do not care which machine they get; others want a specific machine.
- Decision: The booking flow stays one flow. A requested item is a single resource or "any of group" with the bookable resources of the group as candidates. `BookingSlots.FreeStarts` offers a start if every item has one candidate that fits; grid = least common multiple of all candidates, minimum = largest of the smallest minimum per item. After the start, the user picks one of the free candidates (first preselected); the booking stores that resource. The system never assigns a resource on its own. Rules: [booking UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-ui/spec.md); details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-05-add-any-resource-of-group/design.md).
- Consequences: The grid of all candidates can hide starts that one candidate alone would allow. No URL for "any of group" yet.

## 026 – Blocked times as blocked instances in the conflict check, save with explicit choices
- Date: 2026-12-05
- Status: Superseded by 050 (saving with explicit choices)
- Context: Booked Scheduler cut blackouts and bookings automatically; operators need to block resources, sometimes single instances and without known end.
- Decision: Blocked instances enter the existing instance check as intervals; saving a blocked time asks keep or cancel per affected booking and saves both in one transaction. Rules: [blocks spec](https://github.com/josxha/slotter/blob/main/openspec/specs/blocks/spec.md); details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-05-add-blocked-times/design.md) (D2, D5).
- Consequences: Kept bookings can exceed the instances during a blocked time. No recurrence. Blocked times have no own history; the event log records changes.

## 027 – Second-level cache for catalog queries only
- Date: 2026-12-05
- Status: Accepted; partly superseded by 035
- Context: Pages read the same resources, options and opening hours on every render. A shared result cache must never hand one user's data to another and must not serve stale data to the booking checks.
- Decision: `EFCoreSecondLevelCacheInterceptor` with the in-memory provider (`Slotter/Data/QueryCache.cs`). A query is cached only if every table it reads belongs to `QueryCache.CachedTypes` (resources, groups, options, opening hours, role names); these tables hold no user data, which a test asserts. Every database test fails if a query reading any other table was cached. Queries inside explicit transactions (booking, blocked time and catalog writes) bypass the cache. `QueryCacheInvalidator` clears the whole cache after any write to a cached table, on commit when inside a transaction; this also covers cascade deletes and `ExecuteDelete`, which the library's own per-table invalidation does not see. Entries expire after `QueryCache:ExpirationMinutes`. No Redis or Valkey provider: Slotter runs as one process on one SQLite file, so a shared cache would add a service without benefit.
- Consequences: A reader that started before a write commits can store the old result after the clear; the expiry bounds this to minutes. The access and opening-hours checks of a booking read cached catalog data, so in this race a revoked access can stay effective until expiry; only the conflict check inside the transaction is uncached. `QueryCache:ExpirationMinutes` is validated at startup (1–1440). Queries joining user tables (permissions, bookings) are not cached; permission checks keep their short per-circuit cache. Raw SQL writes outside EF Core leave the cache stale until expiry.

## 028 – Keep integer keys for domain entities and string GUIDs for Identity
- Date: 2026-12-05
- Status: Accepted; partly superseded by 035
- Context: Domain entities use auto-increment `int` keys (event log `long`); accounts and roles use the string GUIDs of ASP.NET Core Identity. The question was whether to unify them.
- Decision: Keep both. `int` keys are SQLite row ids: compact, ordered and readable in URLs and logs. Identity keys stay as Identity creates them; changing them needs a custom Identity key type and a migration of every account reference without user-visible gain. Sequential ids in URLs reveal counts but grant no access: every page and service checks permissions before loading by id.
- Consequences: Ids of accounts and roles are strings in code and URLs, others are numbers. A public, unauthenticated page that exposes ids would need a separate, non-guessable identifier.

## 029 – NuGet packages evaluated
- Date: 2026-12-05
- Status: Accepted; partly superseded by 035
- Context: Check which packages reduce own code or risk.
- Decision: Adopted `EFCoreSecondLevelCacheInterceptor` (decision 027). Pinned `SQLitePCLRaw.bundle_e_sqlite3` 2.1.14 above the version EF Core 10.0.1 brings (advisory GHSA-2m69-gcr7-jv3q). Not adopted now: `HybridCache` alone (would need explicit cache keys and invalidation per service), Redis/Valkey providers (see 027), `FluentValidation` (domain rules are plain static classes with issue codes and tests). Candidates for later work: `bUnit` for component tests instead of manual browser checks, `Ical.Net` for calendar attachments in booking emails.
- Consequences: Remove the SQLitePCLRaw pin after an EF Core update that references a fixed version.

## 030 – Booking calendar as own component without personal data in entries
- Date: 2026-12-05
- Status: Accepted
- Context: Users need a day view of all resources to find and select free times.
- Decision: Own Razor component with a small JS module instead of a scheduler library; the server leaves the id and name of other users' bookings out of the entries unless the viewer may view bookings. Rules: [booking-calendar spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-calendar/spec.md); details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-05-add-booking-calendar/design.md) (D1–D3).
- Consequences: Day and week view (days stacked), no month view. Rows do not map to physical instances.

## 031 – Live calendar updates over the Blazor circuit
- Date: 2026-12-06
- Status: Accepted
- Context: Open calendars showed old data until reload. Options were polling from each page or pushing changes to open pages.
- Decision: A singleton `DataChanges` reports the entity types written by committed EF Core commands (`Slotter/Data/DataChanges.cs`). The calendar subscribes and re-renders over its existing Blazor Server circuit; a one-minute timer covers the passing time. The query cache invalidation (027) uses the same source. Details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-06-update-booking-calendar-live/design.md).
- Consequences: Only writes of the own process are pushed; others appear with the minute timer. Each open calendar reloads after relevant writes, debounced by 500 ms and at most 5 s late. A failing page handler is only logged; the cache invalidation still fails the write.

## 032 – Events as owners of bookings and blocked times
- Date: 2026-12-06
- Status: Accepted
- Context: Introductions and workshops occupy resources: some are used (count as usage), others only blocked. Booked Scheduler modelled them as separate resources and manual blackouts.
- Decision: An event stores its resources with mode "use" or "block". Used instances are single-resource bookings of the responsible user linked by `Booking.EventId`; blocked resources are one blocked time each linked by `BlockedTime.EventId`. `EventService` reconciles both on every save and cancel in one transaction. Availability counts blocked times and other events, not ordinary bookings, which go through the keep-or-cancel flow of blocked times. Rules: [events spec](https://github.com/josxha/slotter/blob/main/openspec/specs/events/spec.md); details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-06-add-events/design.md).
- Consequences: Booking usage, conflict checks and lists see events without extra queries. Booking and blocked time services must reject direct changes of linked rows. A blocked time saved over event bookings does not list them as affected; they stay like kept bookings.

## 033 – Event registration separate from bookings
- Date: 2026-12-06
- Status: Accepted; partly superseded by 035
- Context: Users register for introductions and workshops with limited places, answer questions and may get a role on completion. The legacy approach was one booking per participant on an "introduction" resource.
- Decision: A registration is its own entity `EventRegistration` and occupies no resource; the event's used resources already count as usage. Registering runs in a `BEGIN IMMEDIATE` transaction, so counting places and inserting cannot interleave. Questions reuse the booking attribute rules; answers are stored as copies. Access rules live in the pure class `EventRegistrationRules`. Rules: [event-registration spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-registration/spec.md); details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-06-add-event-registration/design.md).
- Consequences: Registrations do not appear in booking lists or the calendar; "My bookings" shows them in a separate section. Registering needs no "Book resources" permission. One row per user and event: registering again after a cancellation replaces the old data; the event log keeps the history.

## 034 – Anonymize instead of delete for data kept for statistics
- Date: 2026-12-06
- Status: Accepted
- Context: Personal data must not be kept longer than needed, but bookings and registrations feed usage statistics. Deleting an account with "keep bookings" left notes, booking fields and history behind and deleted all registrations.
- Decision: Kept data is anonymized: users, free text (note, booking fields, answers, cancellation reasons) and booking history are removed; resources, options, period, price, status, fee and completion stay and show "deleted user". Account deletion and the manual data cleanup (`Slotter/DataCleanup`) share the same anonymizers. Accounts store creation and last activity time for the inactive-account cleanup. Rules: [data-cleanup spec](https://github.com/josxha/slotter/blob/main/openspec/specs/data-cleanup/spec.md); details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-06-add-data-cleanup/design.md).
- Consequences: Booking history of anonymized bookings is gone. Upcoming bookings of deleted accounts are deleted, since they hold no usage yet. The event log and event history refer to accounts by id (new `UserId` detail, responsible user as id), so names can be removed after a rename; entries written earlier are matched by the current name. Cleaning up accounts or the event log also needs "Manage users" or "View event log". A scheduled cleanup can call the internal `DataCleanupService.RunAsSystemAsync`; it is not configured yet.

## 035 – PostgreSQL instead of SQLite
- Date: 2026-12-06
- Status: Accepted
- Context: SQLite lacks features EF Core offers on PostgreSQL (JSON columns, row and advisory locks, concurrent writers, case-insensitive Unicode functions without custom functions). The installation has no data worth keeping.
- Decision: PostgreSQL only, through `Npgsql.EntityFrameworkCore.PostgreSQL`. All earlier migrations are replaced by one `InitialCreate`; no data migration from SQLite. `DateTime` columns are `timestamp without time zone` with kind Unspecified (local wall-clock times as before). JSON values (event log details, change lists) are `jsonb`. The built-in role `Administrator` is seed data of the model. Every transaction first takes a transaction-scoped advisory lock (`WriteLock`, 30 s lock timeout) and every `SaveChanges` runs in a transaction, which keeps the check-then-save semantics SQLite's `BEGIN IMMEDIATE` gave (supersedes the SQLite parts of 013, 014, 015, 023, 027, 028, 029 and 033). Tests run against PostgreSQL via Testcontainers; a migrated template database is cloned per test. Alternatives: supporting both providers (two migration sets, tests against both); serializable isolation with retries (every service would need retry handling).
- Consequences: Operators run a PostgreSQL server (`compose.yaml` includes one). Tests need Docker or `SLOTTER_TEST_POSTGRES`. Writes through `SaveChanges` or explicit transactions stay serialized, which is enough for the expected load; bulk `ExecuteUpdate`/`ExecuteDelete` outside a transaction are not. Migrations skip the write lock; Npgsql locks the migrations history table inside the migration transaction, so an interrupted migration no longer leaves a lock row behind. The database needs a UTF-8 locale for case-insensitive search with umlauts. Contexts must be created with the Identity schema option (`DatabaseOptions.IdentitySchema`), otherwise Identity builds a different model.

## 036 – Session advisory lock around migrations
- Date: 2026-12-06
- Status: Accepted
- Context: Npgsql's migration lock is a table lock inside the migration transaction. With more than one pending migration it is released when the first migration commits, so a second instance starting at the same time applied the next migration again and failed.
- Decision: `MigrateDatabaseAsync` holds a session advisory lock (`MigrationLockKey`) on its own unpooled connection from the check for pending migrations until `MigrateAsync` returns; closing the connection frees the lock (a pooled connection would keep it, e.g. after a cancellation right after the grant). The wait is bounded by the migration timeout (refines 035).
- Consequences: Concurrent starts run their migrations one after another; the second finds nothing pending. A killed instance releases the lock when its connection closes.

## 037 – MudDataGrid for long management lists
- Date: 2026-12-07
- Status: Accepted
- Context: Administrators need to sort and search the resource, blocked time, event, participant and user lists.
- Decision: These lists use `MudDataGrid` with single-column sort and one search field; the server-paged user list sorts in the query. Short and time-ordered lists stay `MudTable`. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-07-add-sortable-lists/design.md).
- Consequences: Without a chosen column each list keeps its service order.

## 038 – Specs state intent, design and technology live elsewhere
- Date: 2026-12-16
- Status: Accepted
- Context: Specs are the source of Slotter and should hold if it is implemented with other architecture decisions. Some requirements named colours, component types, placement or technology, so a design change such as a button colour became a spec change.
- Decision: Specs describe what users and operators can do and perceive: rules, texts, URLs, configuration keys, required distinctions and quality constraints. Concrete design lives in the theme (`SlotterTheme`) and components; technical choices in `design.md` of a change and in this log. Rule in `openspec/config.yaml`; details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-16-separate-spec-from-technology/design.md).
- Consequences: Design changes need no spec change as long as the specs stay true. The look is reviewed through screenshots in the docs and the pull request.

## 039 – Acceptance tests with Reqnroll and Playwright
- Date: 2026-12-17
- Status: Accepted
- Context: Unit and integration tests call services and render pages without a browser. Nothing checked that a user can do a spec scenario in the browser, e.g. that interactive components react once the Blazor circuit is connected.
- Decision: Project `Slotter.AcceptanceTests` with Reqnroll (Gherkin, xUnit) and Playwright for .NET (Chromium). The build generates the Gherkin features from `openspec/specs/*/spec.md` with the deltas of open changes applied (MSBuild inline task): capability = `Feature`, requirement = `Rule`, scenario = `Scenario`, GIVEN/WHEN/THEN bullets = steps. A committed list names the covered scenarios: a listed scenario with an unbound step fails, an unlisted one with all steps bound fails, others are skipped. Each scenario starts the app on Kestrel (`WebApplicationFactory.UseKestrel`) with its own database cloned from the migrated template (as in `Slotter.Tests`) and a clock fixed to a Monday, 09:00. Steps arrange data through services and act only through the browser; navigation waits for the first render batch of the circuit. Alternatives: hand-written feature files (repeat the specs and drift from them), bUnit (no browser, no circuit), Selenium (slower, no traces), Playwright without Gherkin (scenarios no longer read like the specs).
- Consequences: The specs are the only copy of each scenario. Step wording in specs must stay consistent so bindings can be reused (standard phrasings in `openspec/config.yaml`); a reworded step of a covered scenario fails CI until the bindings follow. Covering a scenario is a reviewed line in the list. Bindings fill in what a spec leaves open (e.g. a default resource). A pull request with a spec change runs its new scenarios before archiving. Only scenarios done in the browser are covered; rules stay in `Slotter.Tests`. CI installs Chromium in a separate job and uploads Playwright traces of failed scenarios. Running all tests locally needs Docker and a browser installed once.

## 040 – .NET 11
- Date: 2026-12-17
- Status: Accepted
- Context: Decision 001 chose .NET 10. .NET 11 and EF Core 11 are released; the dependencies have versions for them.
- Decision: Target .NET 11 (`net11.0`, SDK and runtime images 11.0) with EF Core 11 and Npgsql 11. Replaces the .NET version in decision 001.
- Consequences: Contributors need the .NET 11 SDK and `dotnet-ef` 11. EF Core Tools 11 no longer brings `Microsoft.EntityFrameworkCore.Design`, so the app references it.

## 041 – Code coverage with coverlet and Codecov
- Date: 2026-12-17
- Status: Accepted
- Context: Reviewers could not see which code the tests run.
- Decision: CI collects coverage of the `Slotter` assembly with `coverlet.collector` (`coverage.runsettings`, Cobertura, EF Core migrations and `[GeneratedCode]` excluded; compiler-generated lambda classes stay included so unrun handlers count as uncovered) in the unit and the acceptance test job and uploads both to Codecov with the flags `unit` and `acceptance` (`codecov.yml`). Codecov reports after both uploads; its status checks are informational. Alternative: ReportGenerator with a summary in the job log (no history, no pull request comment).
- Consequences: The repository needs the secret `CODECOV_TOKEN`; pull requests from forks upload without it. Coverage of acceptance tests includes all code the app runs during a scenario, so it is reported separately from unit coverage. README shows the coverage badge.

## 042 – Screenshots in pull requests from agents
- Date: 2026-12-17
- Status: Superseded by 047
- Context: Pull requests that change the UI show screenshots so the look can be reviewed without running the app (see 038). GitHub has no API to upload images to a pull request description, so agents cannot use the browser upload.
- Decision: Agents with push access commit screenshots to a temporary branch per pull request and embed their `raw.githubusercontent.com` URL with the commit SHA. The branch is deleted after the merge. Contributors in the browser, including forks, upload images into the description. Alternatives: a permanent screenshot branch (every clone fetches all images), release assets (need a release per pull request), Actions artifacts (cannot be embedded), commits on the feature branch (images end up in `main`).
- Consequences: Clones stay small. Embeds use the commit SHA, so they keep working after the branch is deleted until GitHub removes the unreachable commit; old pull requests may then lose their images.

## 043 – Acceptance tests for all capabilities, fakes only at system edges
- Date: 2026-12-17
- Status: Accepted
- Context: Decision 039 covered only scenarios done in the browser; 424 of 679 scenarios were skipped. The goal is at least 90 % line coverage. LDAP sign-in could not be tested without a directory server.
- Decision: Scenarios of capabilities that state rules (bookings, events, access control, …) are bound to steps that call the app's services in the running app; UI capabilities stay in the browser (amends 039). Account pages are posted over HTTP. Test doubles replace only systems outside Slotter: clock, email, OpenID Connect provider and the LDAP directory, which moves behind `ILdapDirectory`; the real `LdapDirectory` is excluded from coverage. Slotter's own services are never mocked, so a scenario tests the same code a user reaches. Scenarios that would need much more test code than the behavior is worth stay unbound and show as skipped. The coverage goal is 90 % of the lines; Codecov fails a pull request that lowers project coverage. Alternatives: mocking internal services (tests the mock's assumptions, not the app), browser tests for every scenario (slow, rules repeat through the UI).
- Consequences: Each pull request adds the acceptance tests of the scenarios it adds or changes. A new external system gets an interface with a fake. Project coverage was 82.9 % with this change; page code (edit forms, two-factor account pages) needs further unit and browser tests to reach the goal.

## 044 – bUnit for page components
- Date: 2026-12-18
- Status: Accepted
- Context: After decision 043, page code (edit forms, lists, dialogs) held most uncovered lines. Its branches (validation messages, removed rows, conflicts) are too many to cover with spec scenarios in the browser. Decision 027 named bUnit as a candidate.
- Decision: `Slotter.Tests` renders page components with bUnit. `PageTestContext` falls back to a service scope of the real app (`SlotterWebFactory` with a fixed clock), registers MudBlazor services on bUnit's side, uses the app's `IAuthorizationService` and renders the popover, dialog and snackbar providers. Tests find fields and buttons by label, as a user would, and check results in the database. Static account pages stay HTTP tests with the real form mapping. The project coverage goal is 85 % of the lines (supersedes the 90 % of 043); Codecov reports it as the separate check `codecov/project/minimum`, which the `main` ruleset has to require. Alternatives: more Playwright scenarios (slow, need a spec scenario per branch), prerendered HTML only (no interaction).
- Consequences: Page tests run in seconds without a browser. JS interop runs in loose mode, so browser-only behavior (calendar drag, focus) still needs acceptance tests. Project coverage is about 90 % with this change (local measurement).

## 045 – One resource per booking
- Date: 2026-12-18
- Status: Accepted
- Context: Bookings with several resources made the conflict check, price, cancellation deadline, calendar and emails iterate over items, and the booking page needed a combined slot grid. Users rarely booked several resources at once (issue #78).
- Decision: A booking has exactly one resource; the resource, its name, its price per hour and the option values move onto `Booking` (`BookingItem` is removed, `BookingItemValue` becomes `BookingValue`). Several resources at the same time are several bookings, each checked and saved under the write lock. The migration `OneResourcePerBooking` deletes bookings with several resources and moves the single item onto the booking; its down migration is not supported. Deleting a resource deletes its bookings and sends the cancellation email for upcoming ones. History entries keep their stored field name. Supersedes the several-resources part of 023; the conflict check under the write lock and polled reminders stay. Rules: [bookings spec](https://github.com/josxha/slotter/blob/main/openspec/specs/bookings/spec.md). Alternative: keep `BookingItem` with a unique index on `BookingId` (keeps the join and code paths for a 1:1 relation).
- Consequences: Bookings with several resources are lost on update; this is a one-time exception, other schema changes migrate existing data. Booking several resources at once is no longer atomic.

## 046 – Booking fields as rows per resource or group, answers per booking and field
- Date: 2026-12-18
- Status: Accepted
- Context: Resources and groups get their own booking questions and feedback fields (change `add-booking-fields`). Answers must outlive changes of the fields, and fields answered by user and staff need two answers.
- Decision: One table `BookingFields` with either `ResourceId` or `ResourceGroupId` (check constraint). Edits keep field ids, so answers stay linked. Answers are rows of `BookingFieldValues` keyed by booking and field (nullable, set null when the field is deleted) with label, type, phase, who answered and, for checklists, all items at answering time. `Value` is unbounded `text`: a checklist answer is a JSON array of up to 30 items whose escaped length has no useful limit. The field type extends the booking attribute type with `Checklist`, so values are checked and entered like attributes; the question editor of events is shared by resource, group and event forms. Completion is `CompletedAt` and `CompletedById` on the booking. Alternatives: separate tables for resource and group fields (duplicate code), answers as JSON on the booking (no link to the field, harder to move).
- Consequences: Answers do not depend on how the booking stores its resource; a booking asks the fields of its one resource and its group (045). Anonymizing a booking deletes its answers and the completing user.

## 047 – One orphan branch for pull request screenshots
- Date: 2026-12-18
- Status: Accepted
- Context: Decision 042 gave every pull request with UI changes its own temporary screenshot branch. With many pull requests at once the branch list filled with `screenshots/<number>` branches that had to be deleted by hand after each merge.
- Decision: Agents with push access commit screenshots to the orphan branch `pr-screenshots`, one folder per pull request (`<number>/<name>.png`), and embed their `raw.githubusercontent.com` URL with the commit SHA. A changed image gets a new file name, so older embeds keep showing what was reviewed. Agents working from a fork without write access use an orphan branch `pr-screenshots` in the fork and embed the fork's raw URL. Contributors in the browser upload images into the description, as before. The branch is only appended to; nobody force-pushes or rewrites it. Supersedes 042. Alternatives: a branch per pull request (042; many branches to delete), release assets (need a release per pull request), Actions artifacts (cannot be embedded), commits on the feature branch (images end up in `main`).
- Consequences: One branch instead of one per pull request, nothing to delete after a merge, and embeds stay valid as long as the branch is only appended to. Parallel pushes can be rejected; the pusher rebases and pushes again. A full clone also fetches the screenshots; they stay small (1× scale, cropped), and `git clone --single-branch` skips them. Pruning the branch rewrites its history and breaks embeds in old pull requests. Embeds from a fork break when its owner deletes the fork or the branch; the maintainers cannot prevent that.

## 048 – Price unit stored with the price, booking prices per unit
- Date: 2026-12-18
- Status: Accepted
- Context: Resources and option values lent by the day need a price per day (change `price-per-hour-or-day`). A day price stored as an hourly price with 2 decimals is not exact: 10.00 per day is 0.41666… per hour.
- Decision: `Resource` and `ResourceOptionValue` store `Price` and `PriceUnit` (`Hour`, `Day`, stored as string). A booking stores `PricePerHour` and `PricePerDay`; each booked value keeps its price and unit. `PriceCalculator.Rates` adds the base price (resource or replacing value) and the adding values to the sum of their unit and clamps each sum at 0. The total is price per hour × hours + price per day × days (1 day = 24 hours), rounded once to 2 decimals; the payment filter repeats this condition in SQL through `BookingPrice.HasTotal`. The migration `PriceUnit` renames the price columns and makes existing prices per hour, so stored totals stay the same; its down migration is not supported. Alternatives: convert day prices to hourly prices (inexact), one price with a unit per booking (a booking can combine units), one clamp on the total (shows negative rates and needs the interval).
- Consequences: A discount in another unit than the base price is ignored where its unit has no price. A booking of a few hours at a day price costs a share of the day; calendar days are not counted.

## 049 – Logical backups as versioned NDJSON sections
- Date: 2026-12-19
- Status: Accepted
- Context: Administrators need scheduled and one-time backups, encrypted downloads and restores of single sections into the same or another installation (issue #144). `pg_dump` restores only whole databases and needs shell access.
- Decision: A backup is a ZIP file with `manifest.json` and one NDJSON file per section; each line is a table row as `row_to_json`. Tables, keys and references come from the EF model, so new tables need only a section entry; a column snapshot test forces a new format version with an upgrade step when tables change. Restores match records by key in the same instance, otherwise by earlier restores (`BackupOrigins`), unique indexes or equal content, and write with `json_populate_record` in one transaction. A session advisory lock marks a running restore; writes check it in the write lock interceptor. Encrypted downloads use an own envelope: PBKDF2-SHA256 (600,000 iterations) and AES-256-GCM in 64 KiB chunks with a final-chunk flag. The schedule is a database row edited in the UI; one row per scheduled time in `BackupRuns` lets only one instance run it. Rules: [backups spec](https://github.com/josxha/slotter/blob/main/openspec/specs/backups/spec.md). Alternatives: `pg_dump` from the app (whole database only, needs client tools in the image), record types per feature (more code per feature), `age` or ZIP AES for encryption (no maintained .NET library; weak key derivation).
- Consequences: Backups follow migrations without exporter code, but restore through raw SQL bypasses feature services: deleting a record sends no emails and runs no deletion participants. Sections are loaded into memory for preview and restore. Backups do not contain the schema; `pg_dump` stays the safety net for updates.

## 050 – Conflicts of a blocked time computed on read
- Date: 2026-12-19
- Status: Accepted
- Context: Saving a blocked time no longer asks keep or cancel per booking (issue #136); its page lists the bookings that conflict with it until they are cancelled or no longer conflict.
- Decision: Conflicts are not stored. `BlockedTimeService.GetConflictsAsync` computes them from the stored blocked time with the instance check of 026 (all blocked times and bookings, at every moment of the blocked time). `SaveAsync` saves without choices and returns the number of conflicts. `CancelConflictingAsync` checks the conflict and cancels one booking in one transaction. Events keep the keep-or-cancel dialog. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-19-save-blocks-without-conflict-choice/design.md).
- Consequences: The block page runs the conflict query per resource on every load. Nobody is reminded of conflicts outside the block's page.

## 051 – Status messages instead of toasts
- Date: 2026-12-22
- Status: Accepted
- Context: MudBlazor snackbars disappear after a few seconds, are not announced to screen readers and appear far from the action (issue #77, WCAG 2.2.1 and 4.1.3).
- Decision: A scoped `StatusMessages` service holds the messages of the last action and the area they target. `StatusArea` components render them as dismissible `MudAlert`s: a page area below each page title, a form area next to the save buttons, a calendar area above the grid, and a layout fallback. Each area keeps a `role="alert"` region for errors and a `role="status"` region for success and warnings in the DOM at all times. A new action replaces the messages; `ShowOnNextPage` keeps them for one navigation; opening another path clears them. Errors and warnings out of view are scrolled into view; focus does not move. Supersedes the snackbar provider part of 044: `PageTestContext` renders no snackbar provider and registers `StatusMessages` instead. Rules: [app-layout spec](https://github.com/josxha/slotter/blob/main/openspec/specs/app-layout/spec.md). Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-26-accessible-status-messages/design.md).
- Consequences: `ISnackbar` is no longer used; a test fails if a type injects it and another if a page has no `StatusArea`. Pages choose an area per message. bUnit tests read the messages through `PageTestContext.StatusMessages()`, which returns only those of the last action.

## 052 – Email templates edited with Radzen's HTML editor, stored as sanitized HTML
- Date: 2026-12-23
- Status: Accepted
- Context: Operators edit subject, body and button label of every email per language in the web interface, with placeholders for the values of each email (issue #57). MudBlazor has no rich text editor.
- Decision: The body is edited with `RadzenHtmlEditor` from Radzen.Blazor (MIT), which inserts text at the cursor and keeps the selection. Its theme stylesheet and script load only on the edit page, so Radzen styles do not reach other pages. Placeholders are plain `{Name}` tokens with one name per value across all emails. Only customized templates are stored (table `EmailTemplates`, unique per type and language); a reset deletes the row, so defaults stay in the resx files and follow later versions. Bodies are sanitized with HtmlSanitizer (allowlist of text formatting and links with `http`, `https`, `mailto`) when saved and again when rendered; placeholder values are HTML-encoded; the plain-text part is derived from the HTML with AngleSharp. The renderer reads the customized template per email from the database. The backup section `EmailTemplates` holds them (format version 2). Rules: [email templates spec](https://github.com/josxha/slotter/blob/main/openspec/specs/email-templates/spec.md); details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-24-add-email-template-editor/design.md). Alternatives: DevExpress Blazor HTML editor (needs a license key in every build, also in CI), Quill-based MudBlazor extensions (no insert at the cursor, unmaintained), TinyMCE or CKEditor (GPL, placeholders are paid plugins), Markdown (operators would have to learn its syntax).
- Consequences: A second component library is a dependency, limited to one component. Placeholder names of the default texts changed (`{RecipientName}`, `{EventName}`). Every sent email costs one indexed query for its template.

## 053 – Legal documents as Markdown files
- Date: 2026-12-23
- Status: Accepted
- Context: Operators need an optional legal notice, privacy policy and terms of use, per UI language, shown without signing in (issue #147). Privacy policy and terms are long texts that change rarely.
- Decision: Each document is either an external URL or a Markdown file (`Legal:<Document>:File`, `Files:<language>`); the legal notice is a URL only. Slotter renders the files once at startup with Markdig (raw HTML disabled, pipe tables and autolinks on) and removes links whose scheme is not `http`, `https` or `mailto` and shows images as their alternative text. The first LDAP or OIDC sign-in of a new account goes through a confirmation page before the account is created; the verified LDAP entry waits in a data protection cookie for 5 minutes, the OIDC login in the external sign-in cookie. Details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-24-add-legal-documents/design.md). Alternatives: texts in `appsettings.json` (multi-line text is awkward there), an editor in the UI (database storage, versioning, permission and backup section for little use), sanitized HTML (needs an HTML sanitizer dependency).
- Consequences: Changing a document needs a restart. Acceptance times are stored per account, without the document version.

## 054 – Hourly limit of visitor-requested account emails, kept in memory
- Date: 2026-12-24
- Status: Accepted
- Context: Visitors can trigger the registration attempt notice, a new confirmation email and the password reset email for any account without signing in. Without a limit a script can flood one inbox through the instance's SMTP account (issue #120).
- Decision: `AnonymousEmailLimiter` (singleton) allows one email per account, kind and hour, counted from the last email; the slot is reserved before sending, also if the send fails. The pages answer the same whether or not an email was sent; they hand all their emails (also the registration confirmation) to `BackgroundEmailQueue`, a bounded channel read by a hosted service, so the response time does not depend on a send either. State of the limiter is a dictionary in memory keyed by kind and user ID, pruned of expired entries; the clock is `TimeProvider`. Rules: [account-emails spec](https://github.com/josxha/slotter/blob/main/openspec/specs/account-emails/spec.md). Alternatives: a column or table per account (survives restarts and works across several app instances, but needs a migration and a write per request), a per-client rate limiter (the client address depends on each instance's reverse proxy setup and does not protect one inbox against distributed requests).
- Consequences: A restart allows one more email per account and kind and loses queued emails. Several app instances would each allow one email per hour; a database store is needed if Slotter is ever hosted that way.

## 055 – Branding through files read at startup
- Date: 2026-12-24
- Status: Accepted
- Context: Operators want their own logo, tab icon and accent colour and no visible "Slotter" (issue #60), without a database change.
- Decision: `App:Logo` and `App:Favicon` are file paths, read into memory at startup (at most 1 MB) and served at `/branding/logo` and `/branding/favicon` with the content hash in the query and an immutable cache header; SVG gets a sandbox Content-Security-Policy. `App:PrimaryColor` replaces only the primary colour of the theme and the email button; startup fails below a contrast of 4.5:1 to white. `{ProductName}` returns `App:Name` and keeps its name, so stored templates need no migration; `{Logo}` is filled after sanitizing with an image by absolute URL. A unit test fails when a UI text contains "Slotter". Details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-24-add-branding-settings/design.md). Alternatives: URLs to images on other hosts (browsers would load them from there), upload in the UI (storage, permission, backup section), images attached to emails (multipart/related, larger mails).
- Consequences: Changing an image needs a restart. Mail programs that block remote images show the instance name instead of the logo.

## 056 – Decimal inputs accept point and comma
- Date: 2026-12-24
- Status: Accepted
- Context: MudBlazor parses decimal inputs with the component culture and allows group separators: in German "1.50" became 150, while `MudNumericField` without a format parsed invariantly, so "1,5" became 15.
- Decision: Price, fee and booking duration inputs use `DecimalConverter`. It shows the number with the decimal separator of the current culture and no group separators, accepts "." and "," as decimal separator and rejects input with more than one separator. Prices take at most 2 decimals. The culture's group separator followed by exactly 3 digits ("1.000" in German, "1,000" in English) is rejected, as it may mean a thousand.
- Consequences: Group separators cannot be typed. Prices in inputs are shown without group separators ("1234,50"). A duration of "1,000" hours in English or "1.000" in German needs to be typed without the decimals.

## 057 – Own iCalendar writer for subscription feeds
- Date: 2026-12-24
- Status: Accepted
- Context: Users subscribe to their bookings and events in calendar apps through a secret link (issue #184). The feed needs a small part of RFC 5545: events with UTC times, text escaping and line folding.
- Decision: `CalendarFeedWriter` writes the feed (about 100 lines). Times are written in UTC, so no time zone definitions are needed. The token is 32 random bytes, Base64url, stored in plain text in `AspNetUsers.CalendarFeedToken` (unique index), so the page can show the link again; backups without secrets leave it out (format version 7). Tests parse the output with Ical.Net, which is a test dependency only. Details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-24-add-calendar-feed/design.md). Alternatives: Ical.Net at runtime (pulls in NodaTime for one output format), a hashed token (the link could only be shown once).
- Consequences: The writer has to follow RFC 5545 changes itself. Anyone with database access can read the links.

## 058 – Usage statistics aggregated in memory
- Date: 2026-12-24
- Status: Accepted
- Context: Statistics count bookings per resource and group and break them down by options, booking attributes and fields, and user attributes (issue #62). These values live in different tables and as snapshots on the booking.
- Decision: The service loads the counted bookings of the period with their values in one split query; a pure calculator computes table, charts and filters in memory. No table and no migration. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-24-add-usage-statistics/design.md).
- Consequences: Memory and load time grow with the number of bookings in the period. Saved statistics pages need a later change.

## 059 – No lock in the query cache
- Date: 2026-12-26
- Status: Accepted
- Context: `EFCoreSecondLevelCacheInterceptor` takes a keyed lock (AsyncKeyedLock 8.1.7) around computing the cache key and reading or storing a result (decision 027). Disposing the lock pool enumerates it without its lock, so a query that releases a lock while the app stops makes the shutdown throw (issue #195).
- Decision: `EFLockMode.None`. The lock does not cover the database query, so it never prevented duplicate queries; it does not cover the cache clear of `QueryCacheInvalidator`, so it never prevented stale stores (accepted in 027); the cache and the library's dictionaries it guarded are thread-safe. The key computation used one lock key per result type, which serialized all intercepted queries.
- Consequences: The lock pool is never used, so its disposal has nothing to race with. Two readers of the same query can store the same result twice; the later store wins.

## 060 – Content translations in a jsonb column per table
- Date: 2026-12-27
- Status: Accepted
- Context: Staff enter names and descriptions of resources, groups, options, values, events, templates and announcements in one language; users with another UI language should see them translated (issue #129).
- Decision: The existing columns hold the value in the content language `App:ContentLanguage`. Each of these tables gets a jsonb column `Translations` (culture → name and description) that loads, copies, deletes and backs up with its row. Bookings store the translations of their resource and option snapshots. Uniqueness per language is checked by the services inside the write transaction. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-27-add-content-translations/design.md).
- Consequences: Uniqueness of translated names has no database index. Changing the content language later does not move texts. Translated texts cannot be searched in SQL; lists search in memory.

## 061 – Booking fields as a central list with assignments
- Date: 2026-12-27
- Status: Accepted
- Context: Each booking field belonged to one resource or group. Groups that ask the same question had separate copies, and statistics showed one filter per copy (issue #192).
- Decision: Booking fields are stand-alone records. Groups and resources assign them through a table with position and "required", like options. The booking rules work on copies of the assigned fields that carry "required". The migration merges fields that are identical in label, type, length, choices, link, phase and answering side, and moves stored answers to the kept field. The backup upgrade from format 9 splits fields without merging. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-27-add-shared-booking-fields/design.md).
- Consequences: Changing a field changes it for every group and resource. A field cannot be deleted while assigned. Statistic links that named a merged field id lose that breakdown.

## 062 – Resource groups hold booking defaults, resources override them
- Date: 2026-12-27
- Status: Accepted
- Context: Booking settings (price, slot length, buffers, cancellation deadline, opening hours, access) were set on each resource, so resources of one group had to be kept in step by hand (issue #199).
- Decision: Every resource belongs to a group. Group and resource store the settings in the same owned type `BookingSettings`; `Resource.Overrides` flags which settings the resource sets itself. Unmapped properties on `Resource` read the group's value unless the flag is set, so services and rules read resolved values without a separate resolver. Group, own access roles and own role schedules load through auto-includes; queries are split to keep these joins small. Existing data is converted in C# after the migration and after a restore: ungrouped resources go to a group "Other", each group gets the most common values of its resources, others become overrides. Backup format 12. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-27-add-resource-group-defaults/design.md).
- Consequences: A resource cannot exist without a group. `ExecuteUpdate`, LINQ filters and projections must use the stored columns (`Own`, `Overrides`) or load the entity; reading a setting from a group that is not loaded throws. Split queries apply to every query; they can read rows from different moments outside a transaction. Changing a group changes all its resources that do not override the setting. The upgrade code runs against the current model and must keep working while format 9 backups can be restored.

## 063 – Internal names for options and booking fields
- Date: 2026-12-27
- Status: Accepted
- Context: Similar options (e.g. two material lists) and fields with the same label (e.g. "Purpose" for two groups) could not be told apart in administration, and option names had to be unique although users should see the same name (issue #193).
- Decision: Options get an optional display name; the name stays unique and is shown only in administration. Translations of an option now translate the shown name (display name, else name), so existing translations need no migration. Booking fields get a unique name besides their public label; the migration names existing fields by their label and numbers duplicates. A resource may not use two options with the same shown name. Statistics merge options with the same shown name. Backup format 13 names fields of older backups like the migration. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-27-add-internal-names/design.md).
- Consequences: Uniqueness of shown names per resource is checked by the services, not by an index. Bookings keep the shown name of the time of booking. Field names of an older backup depend on the order of its rows, as in the migration.

## 064 – Budget charges as columns, balance computed on read
- Date: 2026-12-27
- Status: Accepted
- Context: Bookings, event registrations and the resource bookings of events can be charged to a budget (issue #61). The remaining amount must stay correct when charges are cancelled, changed, reserved on a waiting list or promoted, and when paid fees of an event on the budget add income.
- Decision: Bookings and registrations get `BudgetId` and `BudgetPurpose`, events get `BudgetId`; a charge writes a paid payment that points to the budget. No balance is stored: `BudgetCharges` computes used, reserved and income from the bookings and registrations inside the `WriteLock` transaction that checks and saves a charge. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-27-add-project-budgets/design.md).
- Consequences: Each charge check sums the budget's charges; the remaining amount cannot drift from the charges. Statistics and personal balances need their own change.

## 065 – Views as roles or users in the sign-in cookie
- Date: 2026-12-27
- Status: Accepted
- Context: Users with the right permission should see Slotter as roles or as another user to check access, without a second account and without gaining permissions (issue #88).
- Decision: A view re-issues the Identity cookie, non-persistent. A view as user carries the viewed user's principal, a view as roles the viewer's own; both add claims with the viewer's id and security stamp and the selected roles, like the actor claim `act` of RFC 8693. The cookie's `OnValidatePrincipal` checks a view on every request and ends it when it is no longer allowed; `PermissionStore` and the role lookups of resources, events and announcements read the view's roles. Account pages are blocked in a view. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-27-add-view-as/design.md).
- Consequences: Every request in a view costs a few database queries. Actions in a view as user are recorded as the viewed user's; only start and end of a view name the viewer.

## 066 – Automatic cancellation without an acting user
- Date: 2026-12-27
- Status: Accepted
- Context: Events with too few participants at a deadline are cancelled by the per-minute background run, not by a person (issue #191). The manual cancellation needs a user with "Manage events", and a minimum that was reached must not be checked again when people cancel later.
- Decision: Manual and automatic cancellation share one transaction and one notification step; the automatic one passes no acting user instead of a system principal. The event stores `CancelledAutomatically` with no reason text, so pages, emails, bookings and the history show the reason and "automatic" in the reader's language. `MinimumCheckedAt` marks a reached minimum; changing minimum or deadline clears it. Deadlines in days count on the wall clock, in minutes and hours in real time. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-27-add-event-minimum-participants/design.md).
- Consequences: Records without an actor (history, bookings, event log) need the automatic flag to be told apart from deleted users. A crash between the commit and the notifications loses the emails and log entries of that cancellation, as for manual ones.

## 067 – Booking horizon counts the start, with its own ignore permission
- Date: 2026-12-28
- Status: Accepted
- Context: Operators want to limit how far ahead resources can be booked (issue #201). Open were whether the start or the end counts and whether "Book for others" lifts the limit.
- Decision: The start counts; the latest start is now plus the horizon of the resource (group default, resource override, empty = no limit). A new permission "Ignore booking horizon" turns a violation into a warning, like "Ignore buffer times"; "Book for others" alone does not lift it. The check runs in `BookingService` next to "start not in the past", because the pure rule check has no clock; free start times and calendar slots apply the same cut-off. Details: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-28-add-booking-horizon/design.md).
- Consequences: Long bookings that start in time may end beyond the horizon. Event bookings and blocks are not limited.

## 068 – Wiki content as sanitized HTML from the existing editor
- Date: 2026-12-28
- Status: Accepted
- Context: Staff need pages with instructions and rules, with formatting, tables and links, readable per audience and exportable (issue #101). Slotter already ships the Radzen HTML editor for email templates (decision 052).
- Decision: Wiki pages are edited with the Radzen HTML editor and stored as HTML, sanitized with an allowlist on every save and again when shown. A plain-text column holds the text without markup for the search (`ILIKE`). Each change of title or content adds a version row; an optimistic revision number rejects concurrent saves. Markdown export converts the stored HTML with ReverseMarkdown (MIT); PDF comes from the browser's print dialog with a print style sheet. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-28-add-wiki/design.md).
- Consequences: No Markdown editor or renderer to maintain, and editors need no Markdown knowledge. Exported Markdown loses underline and cell merges. Images are not supported. Search is a substring match without ranking, sufficient for a few hundred pages.

## 069 – Sets and members as resources
- Date: 2026-12-28
- Status: Accepted
- Context: Resources with several instances could not tell their units apart, so a broken unit could not be blocked and the maintenance log (#126) had nothing to attach to. Bookings never name a unit and should not.
- Decision: `Resource.Kind` (single, set, member) and `Resource.SetId`. A set is a bookable resource whose members are resources; `Resources.Instances` stays as a stored count kept by `ResourceService` (members of a set, otherwise 1). One query `Bookable()` and the booking rule `NotBookable` keep members out of booking. A blocked member counts as one blocked instance of its set, once per member. No data migration: existing counts become 1. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-28-add-resource-sets/design.md).
- Consequences: Operators recreate resources with several instances as sets. Members carry unused booking columns. Blocks, the event log, deletion and the maintenance log use one target type for every resource.
## 070 – Projects reuse the wiki editor, versions keep the bill of materials as JSON
- Date: 2026-12-28
- Status: Accepted
- Context: Users document what they built and others rebuild it (issue #103). Project pages need formatted text, a bill of materials, members, rebuild links and a version history.
- Decision: Projects reuse the wiki's editor and HTML sanitizer (decision 068) without extracting shared components. Items are rows with a position; each version stores title, content and a JSON snapshot of the items, so restoring brings back the bill of materials. A rebuild is a new project with a nullable link to the original (`SET NULL` on delete). Members are rows; when the last member leaves or is deleted, the author of every version is cleared. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-28-add-projects/design.md).
- Consequences: The wiki and projects share editor behaviour; a later change to the wiki editor applies to both. Item history is readable only through versions, not as separate rows. Images and files are not supported yet.

## 071 – Wallet as a ledger, payments stay status snapshots, refunds in a save interceptor
- Date: 2026-12-28
- Status: Accepted
- Context: Users need a balance that pays bookings and registrations fully or partly and receives refunds, with a manual rest and payment details (issue #221). Online payments (#65) will add top-ups later. Bookings and registrations are cancelled on many paths.
- Decision: Table `WalletTransactions` is the ledger (credit, debit, payment, refund); the balance is the sum, read in the `WriteLock` transaction that pays, so it cannot be overdrawn. `Payments` rows stay status snapshots and get `ManualAmount`, `WalletAmount` and `Details`; writers compute the wallet part from the item's payment and refund transactions and store it on each snapshot, so the status stays when transactions are deleted with an account or not restored. Refunds on cancellation come from `WalletRefundInterceptor`, an EF `SaveChangesInterceptor` that reacts to bookings and registrations entering a cancelled state. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-28-add-user-wallet/design.md).
- Consequences: Every cancellation path refunds without its own code, including later ones. Bulk updates with `ExecuteUpdate` bypass the interceptor and must not cancel paid items. Old `Paid` rows without a manual amount count as paid in full by hand.

## 072 – Free places announced by the minute job from a stored count
- Date: 2026-12-28
- Status: Accepted
- Context: The waiting list no longer promotes in order; everyone on it gets an email when a place becomes free and whoever registers first gets it (issue #225). Places are freed on many paths: cancellation, removal, payment expiry, more or unlimited places, deleted accounts.
- Decision: `Event.AnnouncedFreePlaces` stores the free places last announced, only while somebody waits. The existing per-minute job of `EventRegistrationService` compares it with the current free places of scheduled events that have not started; if there are more, it emails every active waiting user and records "waiting list notified"; then it stores the new count. The migration clears answers, budget and fee of existing waiting entries; entries paid from the wallet keep the fee until the same job refunds the payment. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/archive/2026-12-28-notify-on-free-places/design.md).
- Consequences: No freeing path needs its own notice code, and places freed within the same minute lead to one email. The notice comes up to a minute late. A place taken within that minute is not announced.

## 073 – Payment confirmation as two timestamps, set by a save interceptor, expired by the minute job
- Date: 2026-12-28
- Status: Accepted
- Context: Bookings and event registrations with a price become valid only once paid (issue #224). Payments are written on many paths: booking, registration, mark as paid, wallet pay-later, budget charge; online providers (#65) will add more.
- Decision: `Booking` and `EventRegistration` get `ConfirmedAt` and `PaymentDueAt` (UTC). Awaiting payment = not cancelled, not confirmed, with a deadline; no new status, so every conflict and place query keeps counting awaiting entries. Saving sets either `ConfirmedAt` (nothing open) or `PaymentDueAt = min(saved + Payments:Deadline, start)`. `PaymentConfirmationInterceptor`, a `SaveChangesInterceptor` next to `WalletRefundInterceptor` (decision 071), confirms an awaiting entry when a paid payment snapshot for it is added; the services send the "confirmed" email and event after the commit. The existing per-minute job cancels entries past their deadline without acting user; "not paid in time" is derived (cancelled without actor at or after the deadline) instead of stored. Details and alternatives: [design](https://github.com/josxha/slotter/blob/main/openspec/changes/require-payment-to-confirm/design.md).
- Consequences: A new payment path confirms without its own code. `ConfirmedAt` is never cleared, so later open amounts do not invalidate an entry. Existing rows are migrated as confirmed. Expiry comes up to a minute late.
