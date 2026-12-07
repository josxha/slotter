## Why

The beige background and the violet, brown and red tones look heavy, most of all in the booking calendar. The sign-in and registration pages show the language and account entries as separate buttons instead of the dropdowns of all other pages. The navigation entry "My bookings" also leads to "All bookings" for viewers. A resource whose instances are all blocked still gets an empty free row in the calendar, although nothing can be booked there.

## What Changes

- Neutral colour scheme: white background and surfaces, grey lines, one plain blue for actions and the selected navigation entry. Light tints for calendar entries and schedule bands.
- Language selection and user menu are dropdowns on every page, including the account pages (sign-in, registration, profile).
- "My bookings" is renamed to "Bookings" (navigation entry and page title). The tab of the own bookings keeps its name.
- The calendar omits the free row of a resource when a blocked time blocks all its instances.

## Capabilities

### Modified Capabilities

- `app-layout`: dropdowns on every page, colour scheme.
- `booking-ui`: entry and page "Bookings".
- `event-management-ui`: position of "Events" after "Bookings".
- `booking-calendar`: no free row when all instances are blocked.

## Impact

- `SlotterTheme`, `app.css`, `BookingCalendar.razor.css`, `LanguageSwitcher`, `UserMenu`, new `StaticMenu`/`StaticMenuItem`, `CalendarLayout.Rows`, resx (en, de).
- Docs: `docs/features/bookings.md`, `docs/features/booking-calendar.md`, other feature pages that name "My bookings"; screenshots.
