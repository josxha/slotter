// Click-and-drag selection of free slots in the booking calendar. Pointer events cover mouse, pen and touch; on touch the
// selection starts after a long press so that swiping still scrolls. Only the final selection is sent to .NET.
const LONG_PRESS_MS = 350;
const MOVE_TOLERANCE_PX = 10;
// Listener removal per component instance (handle), so a re-rendered grid does not leave listeners on window.
const handlers = new Map();

export function attach(handle, root, dotnet) {
    detach(handle);
    let state = null;
    let timer = null;

    const slotAt = (x, y) => {
        // Entries lie above the slots and stay hit-testable for their tooltips.
        return document.elementsFromPoint(x, y).find(e => e.classList.contains("cal-slot")) || null;
    };

    const clear = () => root.querySelectorAll(".cal-slot.selected").forEach(s => s.classList.remove("selected"));

    // Contiguous free slots from the start slot towards the target slot, within one row, extended to the minimum duration.
    // Without enough free slots for the minimum nothing is selected. The server checks the same rule again.
    const update = target => {
        if (!state || !target || target.parentElement !== state.track) {
            return;
        }
        const slots = state.slots;
        const free = i => i >= 0 && i < slots.length && slots[i].classList.contains("free");
        const from = Number(state.start.dataset.i);
        const to = Number(target.dataset.i);
        const step = to >= from ? 1 : -1;
        let last = from;
        for (let i = from; i !== to + step; i += step) {
            if (!free(i)) {
                break;
            }
            last = i;
        }
        let [a, b] = from <= last ? [from, last] : [last, from];
        b = Math.max(b, a + state.min - 1);
        for (let i = a; i <= b; i++) {
            if (!free(i)) {
                state.range = null;
                clear();
                return;
            }
        }
        state.range = [a, b];
        clear();
        for (let i = a; i <= b; i++) {
            slots[i].classList.add("selected");
        }
    };

    const newState = (slot, active) => {
        const track = slot.parentElement;
        return {
            track, start: slot, active, range: null,
            slots: [...track.querySelectorAll(".cal-slot")],
            min: Math.max(1, Number(track.dataset.min) || 1),
        };
    };

    const begin = slot => {
        state = newState(slot, true);
        update(slot);
    };

    const onDown = e => {
        const slot = e.target.closest && e.target.closest(".cal-slot.free");
        if (!slot || !root.contains(slot) || (e.pointerType === "mouse" && e.button !== 0)) {
            return;
        }
        if (e.pointerType === "touch") {
            state = { ...newState(slot, false), x: e.clientX, y: e.clientY };
            timer = setTimeout(() => { if (state) { state.active = true; update(slot); } }, LONG_PRESS_MS);
            return;
        }
        e.preventDefault();
        begin(slot);
    };

    const onMove = e => {
        if (!state) {
            return;
        }
        if (!state.active) {
            if (Math.abs(e.clientX - state.x) > MOVE_TOLERANCE_PX || Math.abs(e.clientY - state.y) > MOVE_TOLERANCE_PX) {
                cancel();
            }
            return;
        }
        update(slotAt(e.clientX, e.clientY));
    };

    const onUp = () => {
        clearTimeout(timer);
        if (state && state.active && state.range) {
            const resourceId = Number(state.track.dataset.resource);
            const [first, last] = state.range;
            const firstStart = state.slots[first].dataset.start;
            const lastStart = state.slots[last].dataset.start;
            state = null;
            dotnet.invokeMethodAsync("Select", resourceId, firstStart, lastStart).finally(clear);
            return;
        }
        state = null;
        clear();
    };

    const cancel = () => {
        clearTimeout(timer);
        state = null;
        clear();
    };

    // While a touch selection is active, the finger must not scroll the page.
    const onTouchMove = e => {
        if (state && state.active) {
            e.preventDefault();
        }
    };

    // Highlights all entries with the same key (one booking, event or blocked time) over all shown rows and days.
    const highlight = key => {
        root.querySelectorAll(".cal-entry.cal-related").forEach(x => x.classList.remove("cal-related"));
        if (key) {
            root.querySelectorAll(`.cal-entry[data-key="${CSS.escape(key)}"]`).forEach(x => x.classList.add("cal-related"));
        }
    };
    const entryOf = element => {
        const entry = element && element.closest && element.closest(".cal-entry[data-key]");
        return entry && root.contains(entry) ? entry : null;
    };
    // Leaving an entry falls back to the focused one, so that pointer and keyboard do not clear each other's highlight.
    const relate = (e, on) => {
        const entry = entryOf(e.target);
        if (!entry) {
            return;
        }
        const focused = e.type === "focusout" ? null : entryOf(document.activeElement);
        highlight(on ? entry.dataset.key : focused && focused.dataset.key);
    };
    const onOver = e => relate(e, true);
    const onOut = e => relate(e, false);

    root.addEventListener("pointerover", onOver);
    root.addEventListener("pointerout", onOut);
    root.addEventListener("focusin", onOver);
    root.addEventListener("focusout", onOut);
    root.addEventListener("pointerdown", onDown);
    window.addEventListener("pointermove", onMove);
    window.addEventListener("pointerup", onUp);
    window.addEventListener("pointercancel", cancel);
    root.addEventListener("touchmove", onTouchMove, { passive: false });
    // Marks the grid as ready for selection, e.g. for tests that must not press before the listeners exist.
    root.dataset.selectable = "";
    handlers.set(handle, () => {
        delete root.dataset.selectable;
        root.removeEventListener("pointerover", onOver);
        root.removeEventListener("pointerout", onOut);
        root.removeEventListener("focusin", onOver);
        root.removeEventListener("focusout", onOut);
        root.removeEventListener("pointerdown", onDown);
        window.removeEventListener("pointermove", onMove);
        window.removeEventListener("pointerup", onUp);
        window.removeEventListener("pointercancel", cancel);
        root.removeEventListener("touchmove", onTouchMove);
    });
}

export function detach(handle) {
    const remove = handlers.get(handle);
    if (remove) {
        remove();
        handlers.delete(handle);
    }
}

const VIEW_KEY = "slotter.calendar.view";

// The view stored on this device; on the first visit week from minWidth pixels, else day, and stored.
export function preferredView(minWidth) {
    try {
        const stored = localStorage.getItem(VIEW_KEY);
        if (stored === "day" || stored === "week") {
            return stored;
        }
        const view = window.matchMedia(`(min-width: ${minWidth}px)`).matches ? "week" : "day";
        localStorage.setItem(VIEW_KEY, view);
        return view;
    } catch {
        return "day";
    }
}

export function storeView(view) {
    try {
        localStorage.setItem(VIEW_KEY, view);
    } catch {
        // Storage disabled: the choice lasts for this page only.
    }
}
