## Why

Operators need to tell users about short-lived news such as sold-out material or changed opening hours. Slotter has no place for such notes, and the home page shows only a greeting.

## What Changes

- New permission "Manage announcements" and page **Administration → Announcements** (`/announcements`) to create, edit, copy and delete announcements.
- An announcement has a title, a text, an optional visibility period (first and last day), a pin flag and an audience: everyone (also visitors who are not signed in), all signed-in users, or selected roles.
- The home page shows the announcements that apply to the viewer: pinned first, then newest first. Announcements published in the last 7 days are marked "New".
- Changes are recorded in the event log.

Out of scope: sending announcements by email, read status per user.

## Capabilities

### New Capabilities

- `announcements`: data, audience and visibility rules of announcements.
- `announcements-ui`: management pages and display on the home page.

### Modified Capabilities

None.

## Impact

- New entities `Announcement`, `AnnouncementRole`; migration `AddAnnouncements`.
- `AnnouncementService`, `AnnouncementRules`; pages `AnnouncementList`, `AnnouncementEdit`; `Home.razor`.
- `Permissions.ManageAnnouncements`, `EventCategory.Announcements`, resource strings (en, de).
- Docs: new `docs/features/announcements.md`, `docs/features/index.md`, `docs/index.md`, `README.md`.
