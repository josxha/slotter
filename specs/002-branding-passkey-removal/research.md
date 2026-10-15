# Research: Branding and passkey removal

## Mapping the color template to MudBlazor

- **Decision**: One `MudTheme` (`SlotterTheme`) with `PaletteLight`:

  | Template color | MudBlazor palette properties |
  |---|---|
  | Primary #5365D9 | `Primary` (contrast text white) |
  | Text #343044 | `TextPrimary`, `AppbarText`, `DrawerText`, `DrawerIcon`, `ActionDefault`; `TextSecondary`/`TextDisabled` as 70 % / 38 % tints |
  | Background #FAF8F5 | `Background`, `AppbarBackground`, `DrawerBackground` |
  | Surface #E9E5DF | `Surface` (papers/panels), `BackgroundGray`, `Divider`, `DividerLight`, `TableStriped` |
  | Brand #A96F4D | `Secondary`, `Tertiary` |
  | Success #3D8065 | `Success` |

  Error, warning and info keep MudBlazor defaults.
- **Rationale**: The palette drives every MudBlazor component, so no custom CSS is needed
  (Principle I). App bar and drawer use cream so the logo blends in; panels use oat as "subtle
  panels".
- **Alternatives considered**: CSS variables overriding `--mud-palette-*` in `app.css` (bypasses
  the theme API, harder to keep in sync); primary-colored app bar (logo would need its own
  background plate).

## Logo

- **Decision**: Crop `docs/images/logo_with_name.png` to the otter (rows above the lettering),
  make the cream background transparent by flood-filling from the crop border, scale to 160 px
  height and save as `Slotter/wwwroot/images/logo.png`. Shown with `MudImage` at 40 px height next
  to the "Slotter" text.
- **Rationale**: Removes the lettering as requested, 4× density keeps it sharp on HiDPI, the
  transparent background works on any surface.
- **Alternatives considered**: CSS `object-position` cropping of the full image (ships 1.1 MB and
  keeps the lettering in the file); keeping the cream background (visible box on non-cream
  surfaces).

## Removing passkeys

- **Decision**: Remove passkey UI, script, endpoints and resources; set
  `IdentitySchemaVersions.Version2` and add EF Core migration `RemovePasskeys`, which drops
  `AspNetUserPasskeys`.
- **Rationale**: Schema version 3 is what adds passkey storage; dropping back to version 2 removes
  it from the model so the migration reflects the change (Principle IV). No production data exists.
- **Alternatives considered**: Hiding the UI only (dead code and unused table remain).
