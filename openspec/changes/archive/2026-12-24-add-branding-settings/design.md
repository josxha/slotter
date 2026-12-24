## Context

`AppOptions` (section `App`) holds `Name`, `PublicUrl` and `Currency`. `MainLayout.razor` shows `wwwroot/images/logo.png`; `App.razor` links `wwwroot/favicon.png`. `SlotterTheme.Theme` is a static `MudTheme` with primary `#1C6DD0`; calendar styles derive their tones from `var(--mud-palette-primary)`. `EmailTemplateRenderer` hard-codes the action button colour `#1565c0`. Legal documents (decision 053) already read operator files at startup and fail the start on invalid settings. Slotter loads no external resources.

## Goals / Non-Goals

**Goals:**
- Logo, tab icon and accent colour configurable without rebuilding the image.
- No visible "Slotter" left once name, logo and icon are set.
- Invalid settings found at startup, not at the first request.

**Non-Goals:**
- Upload or editing in the UI, storage in the database.
- Dark mode, more palette colours, custom CSS.
- The documentation site, assembly and package names, logs.

## Decisions

- **Files, not URLs.** `App:Logo` and `App:Favicon` are file paths (relative paths start at the app folder, as for legal documents). A URL would make browsers load a resource from another host, which Slotter avoids for privacy. Operators mount the files into the container.
- **Read once at startup, served from memory.** A `Branding` singleton reads each configured file into memory (max 1 MB) and keeps its content type from the extension (`.png`, `.jpg`/`.jpeg`, `.webp`, `.svg`, and `.ico` for the icon). Two anonymous minimal-API endpoints, `GET /branding/logo` and `GET /branding/favicon`, return them. The layout links `branding/logo?v=<hash>` (first 8 hex chars of SHA-256), so browsers cache the file (`Cache-Control: public, max-age=31536000, immutable` for the current hash, `no-cache` for other URLs) and a changed file after a restart gets a new URL. The validator opens each file and `Program.cs` resolves the singleton before the app runs, so an unreadable file fails the start. Without a setting, the layout keeps the static `images/logo.png` and `favicon.png`. Alternative: copy the files into `wwwroot` at startup; rejected, the container file system can be read-only.
- **SVG served with `Content-Security-Policy: sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:`** and `X-Content-Type-Options: nosniff`. An SVG shown through `<img>` cannot run scripts, but opening the URL directly would render it as a document on Slotter's origin; the header prevents scripts there.
- **Validation in `AppOptionsValidator`** (`IValidateOptions<AppOptions>`, `ValidateOnStart`), one message per invalid key: file missing or unreadable, unsupported extension, larger than 1 MB; colour not `#RRGGBB`; contrast to white below 4.5:1 (WCAG 2.x relative luminance). 4.5:1 covers both uses of the accent: links and text on white, and white text on buttons. The message gives the computed ratio.
- **Theme built from settings.** `SlotterTheme.Create(string? primaryColor)` returns the theme with `Primary` replaced; `MainLayout` uses a singleton built once from `AppOptions`. `PrimaryContrastText` stays white (guaranteed by the contrast check). Calendar tones follow automatically through `--mud-palette-primary`. `Secondary`, `Tertiary` and status colours stay neutral.
- **Emails.** `EmailTemplateRenderer` takes the primary colour from `AppOptions` (default `#1C6DD0`, the same as the page theme, replacing the old `#1565c0`).
- **`{ProductName}` keeps its name** and returns `App:Name` instead of the constant "Slotter". Renaming it to `{InstanceName}` would need a data migration of stored templates for no visible gain; its description changes to "Name of this instance".
- **`{Logo}` placeholder.** Added to the common placeholders in `EmailPlaceholders`, marked body-only; the service rejects it in the subject. The renderer replaces it after HTML-encoding the other values with `<img src="{PublicUrl}branding/logo?v=<hash>" alt="{name}" height="48" style="display:block;border:0;">`, or the absolute URL of `images/logo.png` without a configured logo (`App:PublicUrl` is required when email is enabled). Inside a link target (`href`) the marker becomes the URL-encoded instance name. The plain-text part gets the instance name. The editor preview uses the relative URL. Alternative: inline attachment (CID); rejected for now, it needs multipart/related in `IEmailService` and grows every mail; mail clients that block remote images show the alt text. Gmail and Outlook do not show SVG; the docs recommend PNG for logos used in emails.
- **Sender name.** `EmailOptions.FromName` defaults to empty; the sender uses `App:Name` when it is empty.
- **Authenticator issuer.** `EnableAuthenticator.razor` builds the `otpauth://` URI with `App:Name` as label prefix and `issuer`.
- **Texts.** resx values that contain "Slotter" are changed: `Home_Heading` gets a `{0}` for the instance name; `Permission_ManageEmailTemplates_Description`, `EmailTemplates_Help` and `Backups_Err_NewerFormat` are reworded without a name; `EmailPlaceholder_ProductName_Example` uses the instance name in the preview. A unit test fails when a resx value (en, de) contains "Slotter", except the default logo's alt text.
- **Alt text.** With a configured logo, the alt text is the resx string `Layout_LogoAltCustom` ("{0} logo", "Logo von {0}") with `App:Name`; the default logo keeps "Slotter otter mascot".
- **Decision log entry** "Branding through files read at startup" in `docs/development/decisions.md`.

## Risks / Trade-offs

- [Operators must restart after replacing a file] → Documented; same as all other settings.
- [Large or wide logos break the header] → Rendered with fixed height 40 px and `max-width` so the name and menus keep their space; documented recommendation (height ≥ 80 px, transparent background).
- [A colour that passes 4.5:1 can still clash with the neutral greys] → Operator's choice; only readability is enforced.
