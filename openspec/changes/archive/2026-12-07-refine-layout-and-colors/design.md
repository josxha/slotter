## Context

Account pages render as static SSR (`[ExcludeFromInteractiveRouting]`, Identity needs `HttpContext`). A `MudMenu` needs a circuit to open, so these pages showed the entries as separate buttons.

## Decisions

### D1 HTML popover for menus on static pages
`StaticMenu` renders a button with `popovertarget` and a `<div popover>` with the entries (`StaticMenuItem`, the sign-out form). The browser opens and closes it (outside click, Escape) without script and without a circuit. It is placed below its button with CSS anchor positioning; browsers without it place it below the app bar at the right edge, where both menus sit. Interactive pages keep `MudMenu`.
Alternatives: `<details>` does not close on outside click without script. A small JS module would duplicate what the popover attribute does.

### D2 Colours
Palette in `SlotterTheme`: white background, app bar, drawer and surfaces; text `#1F2933`; lines `#E1E4E8`; primary blue `#1C6DD0` (selected navigation uses primary text on the default hover grey); secondary slate `#52606D`; success, error and warning in muted tones that keep 4.5:1 contrast with white text (warning `#975A16`). Calendar entries mix the palette colours (secondary, primary, error) with white via `color-mix`, with a darker left edge: others' bookings grey, own bookings light blue, blocked light red with stripes. Changing the palette changes them too. Schedule colours keep their Okabe–Ito hues with lower fill opacity.

### D3 Free row with a full block
`CalendarLayout.Rows` returns no free row if the blocked entries alone reach the instance count at one moment (one blocked time over all instances, or several together). The rows of the blocked instances stay selectable outside the blocked times.
Bookings alone keep the free row, also when they use all instances at one moment: the free row stays the place to click for capacity that frees up later, as decided when the calendar was introduced. A full block usually means the resource is out of service, so an empty row only adds noise.

## Risks

- Older browsers without the popover attribute (before 2024) show the entries below the button without overlay; links still work.
