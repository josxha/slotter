# app-layout Specification

## Purpose

Defines the page header (instance name, language selection, account menu), the browser tab title and what happens after saving a management form.

## Requirements

### Requirement: Browser tab title
The browser tab title SHALL be "{page name} | {instance name}". The instance name SHALL come from the setting `App:Name` (default "Slotter", not empty) and SHALL also be shown in the page header, unless it is turned off (see "Instance name in the page header").

#### Scenario: Resource list
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** an authorized user opens `/resources`
- **THEN** the tab title is "Resources | Lab booking"

#### Scenario: Default name
- **GIVEN** `App:Name` is not set
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the tab title is "Home | Slotter"

### Requirement: User menu
Every page, including sign-in, registration and profile pages, SHALL offer a user menu in the page header. For signed-in users it SHALL show the user's first and last name, or the user name if both are empty (on small screens it may show only a symbol), and offer "Profile" and "Log out". For anonymous visitors it SHALL show "Log in" and offer "Log in" and, while registration is allowed (see local-accounts), "Register". The navigation SHALL NOT contain these entries.

#### Scenario: Signed-in user
- **GIVEN** signed-in user "jdoe" is named Jane Doe
- **WHEN** "jdoe" opens the user menu
- **THEN** the page header shows "Jane Doe", the menu shows "Profile" and "Log out" and the navigation has no profile or log-out entry

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows "Log in" and "Register"

#### Scenario: Sign-in page
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page header offers the user menu and the language selection like every other page

#### Scenario: Anonymous visitor without registration
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows "Log in" but not "Register"

### Requirement: Language selection
Every page SHALL offer a language selection in the page header that shows the current language and lists all supported languages. Choosing one SHALL reload the current page in that language. For a signed-in user, it SHALL also become the account's preferred language (see account-language).

#### Scenario: Switch to German
- **WHEN** a user on `/resources` chooses "Deutsch"
- **THEN** `/resources` is shown in German

#### Scenario: Switch on the registration page
- **WHEN** a visitor on the registration page chooses "Deutsch" in the language selection
- **THEN** the registration page is shown in German

### Requirement: Return to the list after saving
After a successful save, the forms for resources, resource groups, options, opening hours, users and blocks SHALL show the list of their kind together with the success message; a block with conflicting bookings SHALL show its page instead (see block-management-ui). Creating a role SHALL open the new role's page so members can be added; saving an existing role SHALL show the role list. A save with errors SHALL keep the form.

#### Scenario: Save a resource group
- **WHEN** a user saves the resource group "3D printers"
- **THEN** the resource group list is shown with a success message

#### Scenario: Create a role
- **WHEN** a user creates the role "Student assistant"
- **THEN** the page of "Student assistant" is shown with a success message

#### Scenario: Errors keep the form
- **WHEN** a user saves a resource without name
- **THEN** the form stays open with an error at the name

### Requirement: Midnight in times
Times SHALL be shown in the time format of the current language; opening times use 24-hour format (see opening-hours-management-ui). Midnight SHALL be shown as "00:00" (English "12:00 AM") also when it is the end of a time window or booking; "24:00" SHALL NOT be shown.

#### Scenario: Opening hours until midnight
- **GIVEN** a schedule open Friday 18:00 until the end of the day
- **AND** the UI language is German
- **WHEN** an authorized user opens `/opening-hours`
- **THEN** Friday shows "18:00–00:00"

#### Scenario: Booking until midnight
- **GIVEN** a booking Monday 22:00 until the end of the day
- **AND** the UI language is German
- **WHEN** the user opens the details page of the booking
- **THEN** the interval reads "Montag, 4. Januar 2027, 22:00–00:00"

### Requirement: Prices with unit
Prices of resources, option values and bookings SHALL be shown with their unit: the amount in the configured currency followed by "/ hour" or "/ day" (German "/ Stunde", "/ Tag"). A booking SHALL show its price per hour and its price per day joined by "+", leaving out a price of 0; if both are 0, it SHALL show the price per hour. Totals SHALL be shown without unit.

#### Scenario: Day price of a resource
- **GIVEN** "Sewing machine" with price 20.00 per day
- **WHEN** an authorized user opens `/resources`
- **THEN** the price of "Sewing machine" reads "€20.00 / day"

#### Scenario: German unit
- **GIVEN** "Sewing machine" with price 20.00 per day
- **AND** the UI language is German
- **WHEN** an authorized user opens `/resources`
- **THEN** the price of "Sewing machine" reads "20,00 € / Tag"

#### Scenario: Booking with prices per hour and per day
- **GIVEN** a booking of "Sewing machine" with 0.50 per hour and 20.00 per day
- **WHEN** the user opens the details page of the booking
- **THEN** the price reads "€0.50 / hour + €20.00 / day"

### Requirement: Legal documents in the user menu
When at least one legal document is configured (see legal-documents), the user menu SHALL offer "Legal notice", "Privacy policy" and "Terms of use" for the configured documents, to visitors and signed-in users, on every page. A document given as URL SHALL open that URL, one given as a file its page. Without configured documents, the menu SHALL show none of these entries.

#### Scenario: Visitor sees the legal documents
- **GIVEN** the setting `Legal:LegalNotice:Url` is `https://example.org/imprint`
- **AND** the setting `Legal:PrivacyPolicy:Url` is `https://example.org/privacy`
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows "Legal notice" and "Privacy policy" but not "Terms of use"

#### Scenario: Signed-in user sees the legal documents
- **GIVEN** the setting `Legal:LegalNotice:Url` is `https://example.org/imprint`
- **AND** signed-in user "jdoe" is named Jane Doe
- **WHEN** "jdoe" opens the user menu
- **THEN** it shows "Legal notice"

#### Scenario: No documents configured
- **GIVEN** no `Legal` setting is set
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows no "Legal notice", "Privacy policy" or "Terms of use"

### Requirement: Logo
The setting `App:Logo` SHALL name an image file (PNG, JPEG, WebP or SVG) that every page shows in the page header instead of the Slotter logo, with the alternative text "{instance name} logo". Without the setting, the page header SHALL show the Slotter logo. The file SHALL be readable without signing in.

#### Scenario: Own logo
- **GIVEN** the setting `App:Logo` is a PNG file
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page header shows the configured logo

#### Scenario: Default logo
- **GIVEN** `App:Logo` is not set
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page header shows the Slotter logo

### Requirement: Browser tab icon
The setting `App:Favicon` SHALL name an image file (PNG, ICO or SVG) that every page uses as browser tab icon instead of the Slotter icon. Without the setting, pages SHALL use the Slotter icon, also when `App:Logo` is set.

#### Scenario: Own tab icon
- **GIVEN** the setting `App:Favicon` is a PNG file
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the browser tab icon is the configured icon

#### Scenario: Logo without tab icon
- **GIVEN** the setting `App:Logo` is a PNG file
- **AND** `App:Favicon` is not set
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the browser tab icon is the Slotter icon

### Requirement: Primary colour
The setting `App:PrimaryColor` (`#RRGGBB`) SHALL replace Slotter's accent colour on every page (buttons, links, the selected navigation entry, highlights) and on the action button of emails. Other colours SHALL stay unchanged. Without the setting, Slotter's accent colour SHALL be used.

#### Scenario: Own primary colour
- **GIVEN** the setting `App:PrimaryColor` is `#7B1FA2`
- **WHEN** an authorized user opens `/resources`
- **THEN** the "New resource" button has the colour `#7B1FA2`

#### Scenario: Primary colour in emails
- **GIVEN** the setting `App:PrimaryColor` is `#7B1FA2`
- **WHEN** a visitor registers "jane@example.org" with a valid password
- **THEN** the action button of the confirmation email to "jane@example.org" has the colour `#7B1FA2`

### Requirement: Invalid appearance settings
Startup SHALL fail with a message naming the setting when `App:Logo` or `App:Favicon` names a file that cannot be read, has an unsupported type or is larger than 1 MB, or when `App:PrimaryColor` is not `#RRGGBB` or its contrast to white is below 4.5:1, so text on it and links in it stay readable. Slotter SHALL read the files at startup.

#### Scenario: Missing logo file
- **GIVEN** the setting `App:Logo` names a file that does not exist
- **WHEN** the application starts
- **THEN** startup fails with a message naming `App:Logo`

#### Scenario: Unsupported icon type
- **GIVEN** the setting `App:Favicon` names a GIF file
- **WHEN** the application starts
- **THEN** startup fails with a message naming `App:Favicon`

#### Scenario: Colour with low contrast
- **GIVEN** the setting `App:PrimaryColor` is `#FFD54F`
- **WHEN** the application starts
- **THEN** startup fails with a message naming `App:PrimaryColor`

#### Scenario: Invalid colour format
- **GIVEN** the setting `App:PrimaryColor` is `purple`
- **WHEN** the application starts
- **THEN** startup fails with a message naming `App:PrimaryColor`

### Requirement: White labelling
With `App:Name`, `App:Logo` and `App:Favicon` set, no page, email or authenticator app entry SHALL show the name "Slotter" or a Slotter image. Texts that name the product SHALL use the instance name (e.g. the home page heading "Welcome to {instance name}") or wording without a name.

#### Scenario: Home page heading
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page shows "Welcome to Lab booking"

#### Scenario: No product name on management pages
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** an authorized user opens `/email-templates`
- **THEN** the page does not show "Slotter"

### Requirement: Language of signed-in users
While a user is signed in, every page SHALL be shown in the account's preferred language, on every browser, from the next page load. The language chosen in the browser and the browser's language SHALL apply only while signed out or for accounts without a preferred language. After signing out, the browser SHALL show the language last chosen in it.

#### Scenario: Preferred language in another browser
- **GIVEN** "jdoe" has the preferred language German
- **AND** the UI language is English
- **WHEN** "jdoe" opens `/bookings`
- **THEN** `/bookings` is shown in German

#### Scenario: Choice applies in another browser
- **GIVEN** "jdoe" chose "Deutsch" in the language selection in one browser
- **WHEN** "jdoe" opens `/bookings` in another browser
- **THEN** `/bookings` is shown in German

#### Scenario: Language after signing out
- **GIVEN** "jdoe" chose "Deutsch" in the language selection
- **WHEN** "jdoe" logs out
- **THEN** the home page is shown in German

### Requirement: Status messages
The result of an action (success, warning or error) SHALL be shown as a status message on the page where the action happened or the page it leads to. A status message SHALL stay until the user dismisses it or opens another page; it SHALL NOT disappear on its own.

#### Scenario: Message stays
- **WHEN** a user saves the resource group "3D printers"
- **AND** 10 seconds pass
- **THEN** the resource group list is shown with a success message

#### Scenario: Dismiss a message
- **GIVEN** a user saved the resource group "3D printers"
- **WHEN** the user dismisses the success message
- **THEN** no status message is shown

#### Scenario: Another page clears the message
- **GIVEN** a user saved the resource group "3D printers"
- **WHEN** the user opens `/resources`
- **THEN** no status message is shown

### Requirement: Announced status messages
Assistive technology SHALL announce a status message when it appears, without moving the focus. Error messages SHALL be announced at once; success messages and warnings SHALL be announced without interrupting.

#### Scenario: Error announced at once
- **WHEN** a user saves a resource without name
- **THEN** the error message is announced at once
- **AND** the focus stays on the save button

#### Scenario: Success announced without interrupting
- **WHEN** a user saves the resource group "3D printers"
- **THEN** the success message is announced without interrupting

### Requirement: New action replaces messages
The status messages of an action SHALL replace those of the previous action on the same page. All messages of one action SHALL be shown together.

#### Scenario: Success replaces an error
- **GIVEN** "Prusa MK4" belongs to "3D printing"
- **AND** the group "Old machines" without resources
- **WHEN** the user deletes "3D printing"
- **AND** the user deletes "Old machines"
- **THEN** only the success message is shown

### Requirement: Status messages in view
An error or warning message SHALL be in view when it appears. A success message SHALL NOT change the scroll position.

#### Scenario: Error above the view
- **GIVEN** a user scrolled to the account actions on the page of "ben"
- **AND** "ben" was deleted in the meantime
- **WHEN** the user deactivates "ben" and confirms
- **THEN** the error message is in view

### Requirement: Instance name in the page header
The page header SHALL show the instance name next to the logo on every page. With the setting `App:ShowNameInHeader` set to `false`, it SHALL show only the logo, for logos that already contain the name, with or without `App:Logo`. The browser tab title SHALL keep the instance name, and screen readers SHALL announce the link to the home page with the instance name.

#### Scenario: Name next to the logo
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page header shows "Lab booking"

#### Scenario: Logo without name
- **GIVEN** `App:Name` is "Lab booking"
- **AND** the setting `App:Logo` is a PNG file
- **AND** the setting `App:ShowNameInHeader` is `false`
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page header shows the configured logo
- **AND** the page header does not show "Lab booking"
- **AND** the tab title is "Home | Lab booking"
- **AND** the link to the home page is announced as "Lab booking"

#### Scenario: Slotter logo without name
- **GIVEN** `App:Name` is "Lab booking"
- **AND** `App:Logo` is not set
- **AND** the setting `App:ShowNameInHeader` is `false`
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page header shows the Slotter logo
- **AND** the page header does not show "Lab booking"
- **AND** the link to the home page is announced as "Lab booking"
