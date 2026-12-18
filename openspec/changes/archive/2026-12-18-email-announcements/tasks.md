## 1. Sending

- [x] 1.1 `EmailSentAt`, recipient count on the announcement; migration; verified by `dotnet ef migrations` build and service tests
- [x] 1.2 Recipient query with activity filter; integration tests (role, active, booking, completed event, deactivated)
- [x] 1.3 Email type `Announcement` (resx en, de), event type `Announcements.Sent`; verified by service-level bindings for the "Announcement email" scenarios

## 2. Form

- [x] 2.1 "Send by email" and days field for new announcements, sent time for existing ones; resx (en, de); verified by bindings for "Email options in the form"
- [x] 2.2 Update `docs/features/` announcements page

## Workflow follow-up

- Human review, then `openspec archive email-announcements` and spec links in `docs/` to `openspec/specs/`.
