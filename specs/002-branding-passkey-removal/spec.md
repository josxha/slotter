# Feature Specification: Branding and passkey removal

**Feature Branch**: `002-branding-passkey-removal`

**Created**: 2026-10-15

**Status**: Implemented

**Input**: User description: "remove the passkey; setup a color template (Primary — Slotter blue-violet #5365D9 · Buttons, links, selected navigation, booking actions; Text — Deep ink #343044 · Headings, body text, logo-like contrast; Background — Warm cream #FAF8F5 · Page background, soft surfaces; Surface — Oat #E9E5DF · Subtle panels, dividers, muted areas; Brand — Otter brown #A96F4D · Mascot accents, decorative details; Success — Soft forest #3D8065 · Confirmed bookings, completed actions); use docs/images/logo_with_name.png as site logo, but remove the "Slotter" title from the image"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Recognizable Slotter look (Priority: P1)

A visitor opens any page and sees the Slotter brand: the otter logo in the header, warm cream
background, deep-ink text and blue-violet buttons, links and selected navigation.

**Why this priority**: The brand identity is visible on every page and is the most noticeable part
of this change.

**Independent Test**: Open the home page and an account page; compare the header logo and the colors
of background, text, buttons, links, navigation and dividers with the color template.

**Acceptance Scenarios**:

1. **Given** any page, **When** it loads, **Then** the header shows the otter mascot logo without the
   "Slotter" lettering from the image, next to the product name as text.
2. **Given** any page, **When** it loads, **Then** the page background is warm cream (#FAF8F5) and
   headings and body text are deep ink (#343044).
3. **Given** a page with a primary button, link or selected navigation entry, **When** it is shown,
   **Then** it uses Slotter blue-violet (#5365D9).
4. **Given** a panel, divider or muted area, **When** it is shown, **Then** it uses oat (#E9E5DF).
5. **Given** a success message (e.g. "Your profile has been updated."), **When** it is shown,
   **Then** it uses soft forest (#3D8065).

---

### User Story 2 - No passkeys (Priority: P2)

Users sign in and manage their account with email and password (plus optional two-factor
authentication and external logins); passkeys are no longer offered anywhere.

**Why this priority**: Removes a feature the product does not want to support, reducing surface
area before real users arrive.

**Independent Test**: Visit the login page and the account management area; no passkey option,
page or navigation entry exists, and password login still works.

**Acceptance Scenarios**:

1. **Given** the login page, **When** it loads, **Then** there is no "Log in with a passkey" option
   and the browser is not asked for a passkey.
2. **Given** a signed-in user in account management, **When** they look at the navigation, **Then**
   there is no "Passkeys" entry, and the former passkey pages are not reachable.
3. **Given** a registered user, **When** they sign in with email and password, **Then** sign-in
   works as before.

### Edge Cases

- A browser bookmark to the former passkey management page shows the not-found page.
- Passkeys stored before this change can no longer be used; they are removed together with their
  storage.
- The logo stays sharp on high-density displays and is readable at header size.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The application MUST use the color template for the whole UI: primary #5365D9,
  text #343044, background #FAF8F5, surface/dividers/muted areas #E9E5DF, brand accents #A96F4D,
  success #3D8065.
- **FR-002**: The header MUST show the otter logo derived from `docs/images/logo_with_name.png`
  with the "Slotter" lettering removed from the image.
- **FR-003**: The product name "Slotter" MUST remain visible as text next to the logo.
- **FR-004**: The login page MUST NOT offer passkey sign-in, and no page MUST start a passkey
  request in the browser.
- **FR-005**: Account management MUST NOT offer adding, renaming or deleting passkeys.
- **FR-006**: Server endpoints that only served passkeys MUST be removed.
- **FR-007**: Stored passkey data MUST be removed from the database.
- **FR-008**: All remaining UI text MUST stay available in English and German; texts that only
  belonged to passkeys MUST be removed.

### Key Entities

- **Passkey (removed)**: A stored passkey credential linked to a user account; removed with this
  feature.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of pages show the logo and use only colors from the template for background,
  text, primary actions, panels/dividers and success messages.
- **SC-002**: 0 passkey options, pages or navigation entries remain in the UI in either language.
- **SC-003**: Email/password sign-in, registration and logout succeed on the first attempt after
  the change.

## Assumptions

- "Remove the passkey" means removing the passkey feature entirely (UI, endpoints, browser script
  and stored data), not just hiding it.
- "Remove the 'Slotter' title from the image" means cropping the lettering out of the image so only
  the otter mascot remains; the name is shown as text instead.
- Only a light color scheme is in scope; dark mode is not.
- Error and warning colors keep the component library defaults, as the template does not define
  them.
- Brand otter brown is used as the secondary accent color.
- There is no production data yet, so dropping stored passkeys has no user impact.
