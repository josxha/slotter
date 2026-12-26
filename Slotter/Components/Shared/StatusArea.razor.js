// Brings a status area with an error or warning into view (app-layout "Status messages in view"). "nearest" does nothing when the
// area is already visible; no smooth scrolling, so reduced-motion settings need no check.
export function reveal(element) {
    element?.scrollIntoView({ block: "nearest" });
}
