## Why

Users keep their appointments in a personal calendar app. Today they copy each booking and event registration by hand, and changes or cancellations in Slotter do not reach their calendar.

## What Changes

- New profile page `/account/manage/calendar`: a signed-in user creates a personal subscription link, copies it into a calendar app, resets it (the old link stops working) or turns it off.
- New feed `/calendar/{token}.ics` (iCalendar, RFC 5545), readable without signing in. It lists the user's own bookings and the events the user is registered for or responsible for, from 30 days ago on, with name, start, end and a link to the details page. Cancelled items are left out, so calendar apps remove them at the next refresh.
- The feed of a deactivated or deleted account and a reset or turned-off link answer "not found".
- Operators turn the feature off with `CalendarFeeds:Enabled` (default `true`). Off hides the page and makes every feed answer "not found"; existing links work again when it is turned back on.
- Backups keep subscription links in the users section and leave them out together with passwords and sign-in links.
- Out of scope: feeds of a resource for holders of "View bookings" (optional in the issue; follow-up issue if wanted), single `.ics` downloads, reminders (alarms) in the feed.

## Capabilities

### New Capabilities

- `calendar-feed`: the subscription feed: who owns a link, content, time window, cancelled items, invalid links, operator switch, account events.
- `calendar-feed-ui`: the profile page to create, copy, reset and turn off the link.

### Modified Capabilities

- `backups`: "Secrets in backups" also covers calendar subscription links.

## Impact

- New column for the link token on the account (migration), created on top of the then-current `main`.
- New minimal API endpoint, feed service and iCalendar writer in `Slotter/Calendar/`; `Ical.Net` (MIT) only in the test project; new account page and entry in `ManageNavMenu.razor`.
- New configuration section `CalendarFeeds`; new event types and resx strings (en, de).
- Docs: feature page, configuration table, privacy data inventory, README/feature lists.
- Tests: unit tests for writer, service, endpoint and page; acceptance tests for the new scenarios.
