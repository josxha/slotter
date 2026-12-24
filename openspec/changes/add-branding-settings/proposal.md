## Why

Apart from the instance name (`App:Name`), operators cannot adapt Slotter to their organization. The page header always shows the Slotter mascot, the browser tab always shows the Slotter icon, and buttons and links always use Slotter's blue (#60).

## What Changes

- New optional setting `App:Logo`: an image file that replaces the Slotter logo in the page header.
- New optional setting `App:Favicon`: an image file that replaces the Slotter icon in the browser tab. Independent of the logo, because logos are often too wide for a tab icon.
- New optional setting `App:PrimaryColor`: a hex colour (`#RRGGBB`) that replaces the accent colour of buttons, links, the selected navigation entry, calendar highlights and the action button in emails. The rest of the theme stays neutral.
- Email templates get two placeholders: `{InstanceName}` (`App:Name`) and `{Logo}` (the header logo as image, body only). Operators insert them where they want; default templates stay unchanged.
- Startup fails with a message naming the setting when a file cannot be read, has an unsupported type or is too large, or when the colour is not `#RRGGBB` or has a contrast below 4.5:1 to white.
- The page title from the issue is already covered by `App:Name` (header and browser tab title); no change.
- Nothing configured keeps today's appearance.
- Configured through settings only: no upload in the UI, no database change.

Out of scope: a logo in the default email templates, a colour placeholder (the template sanitizer removes style attributes), a second accent colour, a coloured page header, hiding the instance name next to the logo.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `app-layout`: new requirements "Logo", "Browser tab icon", "Primary colour" and "Invalid appearance settings".
- `email-templates`: new requirement "Branding placeholders"; "Inserted values" inserts `{Logo}` as image.

## Impact

- `AppOptions` (section `App`): `Logo`, `Favicon`, `PrimaryColor`, validated at startup.
- `MainLayout.razor` (logo), `App.razor` (favicon), `SlotterTheme` (primary colour from settings), `EmailTemplateRenderer` (action button colour, `{InstanceName}`, `{Logo}`), `EmailPlaceholders`, template validation and preview.
- Two anonymous endpoints that serve the configured files.
- Unit/bUnit tests, acceptance scenarios.
- Docs: `docs/get-started/configuration.md` (section "Instance"), decision log.
