## Why

Apart from the instance name (`App:Name`), operators cannot adapt Slotter to their organization, and several places show "Slotter" regardless of `App:Name`: the home page heading, the sender name of emails, the `{ProductName}` placeholder, some help texts and the issuer in authenticator apps. The page header always shows the Slotter mascot, the browser tab the Slotter icon, and buttons and links Slotter's blue (#60). Operators want complete white labelling.

## What Changes

- New optional setting `App:Logo`: an image file that replaces the Slotter logo in the page header.
- New optional setting `App:Favicon`: an image file that replaces the Slotter icon in the browser tab. Independent of the logo, because logos are often too wide for a tab icon.
- New optional setting `App:PrimaryColor`: a hex colour (`#RRGGBB`) that replaces the accent colour of buttons, links, the selected navigation entry, calendar highlights and the action button in emails. The rest of the theme stays neutral.
- White labelling: with name, logo and icon set, no page, email or authenticator entry shows "Slotter" or a Slotter image.
  - Home page heading "Welcome to {instance name}".
  - `{ProductName}` in email templates becomes the instance name (default templates already use it in subjects).
  - `Email:FromName` defaults to the instance name.
  - The authenticator app entry uses the instance name as issuer (today "Microsoft.AspNetCore.Identity.UI").
  - Help texts and messages that name Slotter (email templates, backups) are reworded without a name.
- New email template placeholder `{Logo}` (header logo as image, body only). Default templates stay without it.
- Startup fails with a message naming the setting when a file cannot be read, has an unsupported type or is too large, or when the colour is not `#RRGGBB` or has a contrast below 4.5:1 to white.
- The page title from the issue is already covered by `App:Name`.
- Nothing configured keeps today's appearance.
- Configured through settings only: no upload in the UI, no database change.

Out of scope: the documentation site and repository, which stay Slotter; a colour placeholder in emails (the template sanitizer removes style attributes); a second accent colour; a coloured page header; hiding the instance name next to the logo.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `app-layout`: new requirements "Logo", "Browser tab icon", "Primary colour", "Invalid appearance settings" and "White labelling".
- `email-templates`: new requirement "Logo placeholder"; "Common placeholders" (`{ProductName}` is the instance name) and "Inserted values" (`{Logo}` as image) change.
- `email-delivery`: "SMTP configuration": `FromName` defaults to the instance name.
- `local-accounts`: new requirement "Authenticator app entry".

## Impact

- `AppOptions` (section `App`): `Logo`, `Favicon`, `PrimaryColor`, validated at startup.
- `MainLayout.razor` (logo), `App.razor` (favicon), `SlotterTheme` (primary colour from settings), home page heading, `EnableAuthenticator.razor` (issuer).
- Email: `EmailTemplateRenderer` (button colour, `{ProductName}`, `{Logo}`), `EmailPlaceholders`, template validation and preview, `EmailOptions.FromName` default.
- resx texts that name Slotter (en, de).
- Two anonymous endpoints that serve the configured files.
- Unit/bUnit tests, acceptance scenarios.
- Docs: `docs/get-started/configuration.md` (sections "Instance" and "Email"), `docs/features/email-templates.md`, decision log.
