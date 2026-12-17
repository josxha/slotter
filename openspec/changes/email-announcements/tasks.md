## 1. Sending

- [ ] 1.1 `EmailSentAt`, recipient count on the announcement; migration; verified by `dotnet ef migrations` build and service tests
- [ ] 1.2 Recipient query with activity filter; integration tests (role, active, booking, completed event, deactivated)
- [ ] 1.3 Email type `Announcement` (resx en, de), event type `AnnouncementSent`; verified by service-level bindings for the "Announcement email" scenarios

## 2. Form

- [ ] 2.1 "Send by email" and days field for new announcements, sent time for existing ones; resx (en, de); verified by bindings for "Email options in the form"
- [ ] 2.2 Update `docs/features/` announcements page

## Workflow follow-up

- Human review, then `openspec archive email-announcements` and spec links in `docs/` to `openspec/specs/`.
