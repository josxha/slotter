## ADDED Requirements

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
