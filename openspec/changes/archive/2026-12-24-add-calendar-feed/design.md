## Context

- Bookings and events store local wall-clock times of the installation (`OpeningHours:TimeZone`, `LocalClock`).
- The home page agenda already selects "own items" (own uncancelled bookings without event bookings, events registered for or responsible for); the feed applies the same rules with a different period and also checks that the account is active.
- Account pages under `/account/manage` are static server-rendered forms with `ManageNavMenu.razor`.
- Backups copy table columns; `BackupCatalog.SecretColumns` lists columns left out of backups without secrets.

## Goals / Non-Goals

**Goals:**
- Feed readable by common calendar apps (Google Calendar, Apple Calendar, Outlook, Thunderbird) through a plain HTTPS link.

**Non-Goals:**
- Caching, ETags or conditional requests: feeds are small and calendar apps poll every few hours.
- Per-client rate limiting of the feed endpoint (same reasoning as decision 054).
- Localized texts in the feed: entries carry only names and links, which need no translation.

## Decisions

- **Token as a nullable, unique column `ApplicationUser.CalendarFeedToken`.** 32 random bytes from `RandomNumberGenerator`, Base64url (43 characters). One link per user. The column belongs to the users section of backups and is added to `BackupCatalog.SecretColumns`. Account deletion removes it with the row; no `IUserDeletionParticipant` needed. Alternative: own table with several named links per user – more UI and no request for it.
- **Token stored in plain text, not hashed.** The page shows the link at any time, as calendar apps that lose a subscription need it again. Anyone who reads the database can read all bookings anyway. Alternative: store a hash and show the link only once after creation – users would have to reset the link to set up a second device.
- **Minimal API endpoint `GET` and `HEAD /calendar/{token}.ics`** in `Slotter/Calendar/CalendarFeedEndpoints.cs`, anonymous, excluded from antiforgery and the account page gate. Unknown token, deactivated account or `CalendarFeeds:Enabled=false` answer 404 without body. `Content-Type: text/calendar; charset=utf-8`, `Cache-Control: no-cache`, `Referrer-Policy: no-referrer`.
- **Own writer `CalendarFeedWriter`, no runtime dependency.** The feed uses a small subset of RFC 5545: `VCALENDAR` with `VERSION:2.0`, `PRODID:-//Slotter//Calendar feed//EN`, `CALSCALE:GREGORIAN`, `METHOD:PUBLISH`, `X-WR-CALNAME:<App:Name> – <user name>`, `REFRESH-INTERVAL;VALUE=DURATION:PT1H`, `X-PUBLISHED-TTL:PT1H`; one `VEVENT` per item; text escaping (`\`, `;`, `,`, newline); line folding at 75 octets between text elements (a text element too long for one line is split between code points, never inside a UTF-8 sequence); CRLF; times must be UTC (`DateTimeKind.Utc`), other kinds are rejected. Pure functions without EF Core, unit-tested. Alternative: Ical.Net (MIT) at runtime – its strengths (parsing, recurrence rules, `VTIMEZONE`) are not needed here, and it adds NodaTime and a pending 6.x upgrade.
- **Ical.Net as a test-only dependency.** Writer and endpoint tests parse the output with Ical.Net and compare the fields, so a second implementation checks escaping, folding and times. Further tests: lines never exceed 75 octets (multi-byte names, long URLs), CRLF only, every `UID` unique, special characters (`;`, `,`, `\`, newline, emoji) round-trip unchanged.
- **Times in UTC (`DTSTART:20300115T090000Z`).** Local times are converted with the installation time zone; no `VTIMEZONE` block needed and every client shows the right local time. All-day bookings (multi-day resources) stay timed entries from 00:00 to 00:00.
- **Entry fields.** `UID`: `booking-<id>@<host>` / `event-<id>@<host>` (host of `App:PublicUrl`, fallback request host). `SUMMARY`: resource name (booking snapshot) or event name. `URL` and `DESCRIPTION`: absolute link to `/bookings/<id>` or `/events/<id>`, rebased on `App:PublicUrl`. `DTSTAMP`: now. `LAST-MODIFIED`: `ChangedAt ?? CreatedAt` (bookings) or `ChangedAt` (events). `SEQUENCE`: not set (clients replace the whole feed on refresh). `STATUS:CONFIRMED`.
- **Cancelled items are left out, not sent as `STATUS:CANCELLED`.** Subscribed calendars are replaced on each refresh; clients remove missing entries reliably, while `STATUS:CANCELLED` is shown as a normal entry by some clients.
- **`CalendarFeedService`** (`Slotter/Calendar/`): `GetTokenAsync`, `CreateAsync`, `ResetAsync`, `TurnOffAsync` (each records the event after saving, category Authentication: `EventTypes.Authentication.CalendarFeedCreated/CalendarFeedReset/CalendarFeedTurnedOff`, without the token) and `GetFeedAsync(token)`, which returns the items or null. The item queries are written in the service (not shared with `HomeService`, whose period and checks differ) with the period "end ≥ now − 30 days", no upper bound.
- **Options `CalendarFeedOptions` (`CalendarFeeds:Enabled`, default `true`),** validated at startup like other sections. The account page and nav entry check the option; the page answers 404 when off.
- **Page `/account/manage/calendar`** (`CalendarSubscription.razor`): static form posts (create, reset, turn off) with a confirmation step through a second submit, as on other account pages. The link is shown in a read-only text field with a copy button (small JS `navigator.clipboard`), and a `webcal://` link "Open in calendar app".

## Risks / Trade-offs

- [Link leaks (shared screenshot, proxy logs)] → Reset makes the old link invalid at once; the page says to keep the link private. `Referrer-Policy: no-referrer` on the response. Slotter replaces the token in the request path of the technical log (`CalendarFeedTokenEnricher`) and of unhandled-error events.
- [`webcal://` opened over `http://`] → Many clients turn `webcal://` into `http://`, so their first request sends the token unencrypted before the redirect to HTTPS. Accepted: the button is a convenience; the copied link is `https://`. Operators who serve only HTTPS (HSTS, no port 80) avoid it.
- [Calendar apps refresh rarely (Google: up to 24 h)] → Out of Slotter's control; the feature page says changes appear after the app's next update. `REFRESH-INTERVAL` is a hint only.
- [Feed request load from many clients] → One indexed lookup and two queries limited to one user; acceptable without caching.
- [Plain-text token in backups] → Backups are encrypted on download; "without passwords and sign-in links" leaves the token out.

## Migration Plan

- Migration `AddCalendarFeedToken` adds the nullable column with a unique index; no data migration. Created on the then-current `main` (other open PRs add migrations).
- Rollback: the down migration drops the column; existing links stop working.
