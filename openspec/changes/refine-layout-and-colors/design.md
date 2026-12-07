## Context

Account pages render as static SSR (`[ExcludeFromInteractiveRouting]`, Identity needs `HttpContext`). A `MudMenu` needs a circuit to open, so these pages showed the entries as separate buttons.

## Decisions

### D1 HTML popover for menus on static pages
`StaticMenu` renders a button with `popovertarget` and a `<div popover>` with the entries (`StaticMenuItem`, the sign-out form). The browser opens and closes it (outside click, Escape) without script and without a circuit. It is placed below its button with CSS anchor positioning; browsers without it place it below the app bar at the right edge, where both menus sit. Interactive pages keep `MudMenu`.
Alternatives: `<details>` does not close on outside click without script. A small JS module would duplicate what the popover attribute does.

### D2 Colours
Palette in `SlotterTheme`: white background, app bar, drawer and surfaces; text `#1F2933`; lines `#E1E4E8`; primary blue `#1C6DD0` (selected navigation uses primary text on the default hover grey); secondary slate `#52606D`; success, error and warning in muted tones. Calendar entries use light tints with a darker left edge: others' bookings grey, own bookings light blue, blocked light red with stripes. Schedule colours keep their Okabe–Ito hues with lower fill opacity.

### D3 Free row with a full block
`CalendarLayout.Rows` returns no free row if a blocked entry blocks at least as many instances as the resource has. Partial blocks and bookings keep the free row. The rows of the blocked instances stay selectable outside the blocked time.

## Risks

- Older browsers without the popover attribute (before 2024) show the entries below the button without overlay; links still work.
