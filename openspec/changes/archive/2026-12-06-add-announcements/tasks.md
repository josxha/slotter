## 1. Domain

- [x] 1.1 `Announcement`, `AnnouncementRole`, `AnnouncementAudience`, migration `AddAnnouncements`
- [x] 1.2 `AnnouncementRules`: validation, visibility, audience, order, new mark; verified by `AnnouncementRulesTests`
- [x] 1.3 `AnnouncementService` with permission check, event log entries and role deletion; verified by `AnnouncementServiceTests`
- [x] 1.4 Copy keeps every value; verified by `CopyAsNewTests`

## 2. UI

- [x] 2.1 Permission "Manage announcements", navigation entry, list and form; access verified by `AnnouncementPagesTests.Management_page_needs_manage_announcements`, form checked in the browser
- [x] 2.2 Announcements on the home page, also for visitors; verified by `AnnouncementPagesTests.Visitors_see_announcements_for_everyone`
- [x] 2.3 Strings in English and German

## 3. Docs

- [x] 3.1 `docs/features/announcements.md`, feature table and permissions in `docs/features/index.md`, card on `docs/index.md`, `README.md`
