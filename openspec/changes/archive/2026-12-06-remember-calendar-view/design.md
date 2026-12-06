## Decisions

### D1 Store on the device, not in the account
The setting depends on the screen, so it belongs to the device. `localStorage` needs no schema change and works without sign-in data. If storage is disabled, the default applies on each visit.

### D2 Resolve before loading
Without `view` in the URL the page renders a progress bar, reads the stored view after the first render through the JS module, and navigates (replace) to the URL with `view`. This avoids loading and flashing the day view on wide screens. Only the toggle stores a choice; a `view` from a link does not.
