## Why

Slotter keeps the UI language only per browser and has no language per account. Emails therefore use the language of whoever triggered them: a user booked by German-speaking staff, or reached by an announcement, gets German emails even if they read only English. A language chosen on one device does not apply on others. Content translations (#129) also need the recipient's language.

## What Changes

- Each account gets a preferred language (a supported UI language, or none).
- Choosing a language in the language selection while signed in sets the account's preferred language.
- While signed in, pages use the preferred language on every device from the next page load. The browser's choice and the browser language apply only while signed out or without a preferred language. After signing out, the browser keeps the language last chosen in it.
- An account without a preferred language gets the current UI language when it registers, signs in with any login method, or opens a page while signed in from before (remembered sessions).
- Emails to an account are rendered in its preferred language. Without one: the language stored with the booking, registration or waiting-list entry, then the language of the triggering request, then English. This covers account, booking, registration, waiting-list, event and announcement emails; announcements are rendered once per language.
- Invitations to accounts that never signed in keep using the language of the administrator who sends them (fallback rule).
- Stored booking and registration data (labels in the booking history, stored language) is unchanged.

## Capabilities

### New Capabilities
- `account-language`: preferred language of an account, how it is set, and which language emails to an account use.

### Modified Capabilities
- `app-layout`: the language selection sets the preferred language of signed-in users; pages of signed-in users use it.
- `account-emails`: account emails follow the recipient's language instead of the request's.
- `booking-emails`: booking emails use the recipient's preferred language before the booking's stored language.
- `event-registration`: registration emails use the recipient's preferred language before the registration's stored language or the request's language.
- `event-waiting-list`: waiting-list emails use the recipient's preferred language before the entry's stored language.

Announcement and event emails gain the behavior through `account-language` ("Email language"); their requirements say nothing about language today and stay unchanged.

## Impact

- Data: nullable preferred language on accounts (migration, no backfill; set at the next sign-in). Part of the personal data download and the data inventory in `docs/get-started/privacy.md`.
- Code: request localization (new culture provider for signed-in users), `/culture/set`, sign-in manager, email senders (`AccountEmailSender`, `BookingEmailSender`, `RegistrationEmailSender`, waiting-list emails, `EventEmailSender`, `AnnouncementEmailSender`).
- Docs: language section of the user documentation.
