## 1. Data and configuration

- [ ] 1.1 Add `ApplicationUser.CalendarFeedToken` (nullable, unique index) and migration `AddCalendarFeedToken` on the current `main`; verified by `dotnet test Slotter.Tests` (migration and model changes run the full unit suite).
- [ ] 1.2 Add `CalendarFeedOptions` (`CalendarFeeds:Enabled`, default `true`) with startup binding; verified by `ConfigurationTests`.
- [ ] 1.3 Add `CalendarFeedToken` to `BackupCatalog.SecretColumns`; verified by a `Backups` test that a backup without secrets has no token and restore keeps the token of an existing account.

## 2. Feed

- [ ] 2.1 `CalendarFeedWriter`: header properties, `VEVENT` fields, escaping, UTF-8-safe folding at 75 octets, CRLF; verified by `CalendarFeedWriterTests` (output parsed back with `Ical.Net` as test-only package: fields, UTC times, round-trip of `;` `,` `\` newline and emoji, no line over 75 octets, CRLF only, unique UIDs).
- [ ] 2.2 Extract the agenda's own-item filters from `HomeService` into a shared query helper used by home page and feed; verified by existing `HomeServiceTests`.
- [ ] 2.3 `CalendarFeedService`: create, reset, turn off (with event log entries and resx templates en/de), get link, get feed items (own bookings, registered or responsible events once, 30-day period, cancelled left out, deactivated account → null, option off → null); verified by `CalendarFeedServiceTests`.
- [ ] 2.4 Endpoint `GET /calendar/{token}.ics` (anonymous, 404 without body, headers from design.md, absolute links and UID host from `App:PublicUrl`); verified by `CalendarFeedEndpointTests` with `SlotterWebFactory`.

## 3. Profile page

- [ ] 3.1 Page `/account/manage/calendar` with create, copy, `webcal://` link, reset and turn off with confirmation, 404 when off; resx en/de; verified by bUnit/HTTP tests `CalendarSubscriptionTests`.
- [ ] 3.2 Entry "Calendar subscription" in `ManageNavMenu.razor`, hidden when off; verified in `CalendarSubscriptionTests`.

## 4. Acceptance tests

- [ ] 4.1 Bind the steps of the `calendar-feed` scenarios (service level, in `Steps/Service/`) and `calendar-feed-ui` scenarios (browser), and the new backups scenario; list them in `covered-scenarios.txt`; run only these scenarios locally.

## 5. Documentation

- [ ] 5.1 Feature page `docs/features/calendar-subscription.md` with screenshot; README feature list, `docs/index.md` card, `docs/features/index.md` table.
- [ ] 5.2 `docs/get-started/configuration.md`: table for `CalendarFeeds`; `docs/get-started/privacy.md`: subscription token and feed content.
- [ ] 5.3 Decision log entry (own iCalendar writer with Ical.Net in tests, plain-text token); `zensical build --strict` passes.

## Workflow follow-up

- Draft pull request with screenshots, AI review, the person tries the PR and confirms, archive (`/openspec-archive-change`, spec links in docs to `openspec/specs/`), ready.
