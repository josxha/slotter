## Context

Request localization uses `CookieRequestCultureProvider` (`.AspNetCore.Culture`, set by `/culture/set`) and then `Accept-Language` (`LocalizationExtensions`). Bookings and registrations store the request culture (`Booking.Culture`, `EventRegistration.Culture`); waiting-list entries store one too. Each email sender switches `CultureInfo.CurrentCulture`/`CurrentUICulture` itself: booking, registration and waiting-list senders to the stored culture, the others keep the request culture. `BackgroundEmailQueue` captures the culture at enqueue time. `AccountActivity` updates `LastActivityAt` on authenticated requests, at most once per day.

## Goals / Non-Goals

**Goals:**
- One preferred language per account, used for pages of signed-in users and for all emails to the account.
- A language change applies on other browsers at their next page load.

**Non-Goals:**
- A separate language field on the profile page (the language selection is the only control).
- Changing the stored culture of bookings, registrations or waiting-list entries.
- Content translations (#129).

## Decisions

1. **Storage**: nullable `ApplicationUser.PreferredCulture` (max length 16, `[PersonalData]` so the personal data download includes it). Migration adds the column without backfill. Values outside `LocalizationExtensions.SupportedCultures` are treated as none.

2. **Page culture**: new `PreferredCultureProvider`, first in `RequestCultureProviders`. For authenticated requests it returns the user's `PreferredCulture`, read by user id through a small cache (`IMemoryCache`, entries expire 10 minutes after they were read) that `/culture/set` invalidates. Alternative from the issue, a claim in the authentication cookie refreshed on change: rejected, because other browsers keep the old claim until the security stamp is revalidated (`IdentityRevalidatingAuthenticationStateProvider.Interval`), which breaks "from the next page load". A database read per request without cache was also possible; the cache avoids a query per Blazor/static request. Slotter runs as one instance, so local invalidation is enough.

3. **`/culture/set`**: unchanged for visitors (writes the culture cookie). For signed-in users it additionally sets `PreferredCulture` through `UserManager` and invalidates the cache. The cookie is still written, so the browser keeps the last chosen language after signing out.

4. **Setting it at sign-in**: `SlotterSignInManager.SignInWithClaimsAsync` (called by every sign-in path: password, two-factor, LDAP, OIDC, external, after accepting legal documents) sets `PreferredCulture` to the current UI culture if it is null. The request is still anonymous there, so the current culture is the cookie or browser language. Registration sets it when creating the account. `PreferredCultureMiddleware`, after request localization, sets it on authenticated requests when it is null (remembered sessions of existing accounts); it uses the cached value, so it adds no query once the account has a culture.

5. **Email culture**: one helper `EmailCulture.For(ApplicationUser recipient, string? storedCulture)` returns preferred → stored → current UI culture → `en`, each only if supported, and a `CultureScope` (`IDisposable`) that sets and restores `CurrentCulture`/`CurrentUICulture`. It replaces the repeated save/restore blocks in `BookingEmailSender`, `RegistrationEmailSender` (all registration and waiting-list emails; participants fall back to the registration's culture, notices to the request's) and `BookingHistory` (stays on booking culture), and is added to `AccountEmailSender`, `EventEmailSender` and `AnnouncementEmailSender`. Rendering (template lookup, dates, numbers) happens inside the scope, so the queue captures the recipient's culture.

6. **Announcements**: each email is already rendered per recipient (greeting with the name), so each is rendered inside the recipient's culture scope; no grouping needed.

7. **Invitations**: no special case. Accounts created by an administrator have no preferred language until their first sign-in, so the fallback gives the administrator's request culture.

## Risks / Trade-offs

- `/culture/set` is a GET that now changes account data; a cross-site link could change a signed-in user's language. Impact is low and reversible; the existing endpoint shape is kept so the static language menu keeps working without JavaScript.
- Several instances behind a load balancer would serve a stale language for the cache lifetime. Accepted: the cache entry expires a fixed time after it was read from the database, which bounds it. The same bound applies to changes of the column outside `PreferredCultures`, e.g. a backup restore.
- A language chosen on the sign-in page does not change an existing preferred language; after signing in the account language wins. This follows the issue; the user switches again if needed.

## Migration Plan

Additive column, no data migration. Backup format version 8 exports the column; version 7 files restore without it. Existing accounts get their language at the next sign-in or authenticated page load. Rollback: drop the column; behavior falls back to cookie and request culture.

## Open Questions

None.
