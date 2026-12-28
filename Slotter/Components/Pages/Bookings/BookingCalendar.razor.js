// Click-and-drag selection of free slots in the booking calendar, and a shared time axis for its day grids.
// Pointer events cover mouse, pen and touch; on touch the selection starts after a long press so that swiping still
// scrolls. Only the final selection is sent to .NET.
const LONG_PRESS_MS = 350;
const MOVE_TOLERANCE_PX = 10;
// Listener removal per component instance (handle), so a re-rendered grid does not leave listeners on window.
const handlers = new Map();
// Shown time per component instance: the time of day (in hours) at the left edge of the day grids. Kept while the
// grid element is replaced, e.g. after a week without open days, and removed when the page is disposed.
const positions = new Map();

// Hours and track width of a day grid; null while it has no width. The sticky name column covers the start of the
// scroll area, so the part of the track scrolled out of view equals scrollLeft.
const axis = scroller => {
    const cal = scroller.firstElementChild;
    const track = cal && cal.querySelector(".cal-track");
    if (!track || !track.clientWidth) {
        return null;
    }
    return { from: Number(cal.dataset.from), hours: Number(cal.dataset.hours), width: track.clientWidth };
};

const hourToLeft = (a, hour) => (hour - a.from) / a.hours * a.width;

const leftToHour = (a, left) => a.from + left / a.width * a.hours;

export function attach(handle, root, dotnet) {
    detach(handle);
    let state = null;
    let timer = null;

    // Time axis: scrolling one day grid scrolls all others to the same time. The time stays when days or weeks
    // change. The script remembers where it scrolled each grid; scroll events at that position are its own and do
    // not change the stored time, so that a position clamped by a shorter day does not replace the chosen time.
    const set = new WeakMap();

    const scrollTo = (scroller, hour) => {
        const a = axis(scroller);
        if (!a) {
            return;
        }
        const left = hourToLeft(a, hour);
        if (Math.abs(scroller.scrollLeft - left) >= 1) {
            scroller.scrollLeft = left;
            set.set(scroller, scroller.scrollLeft);
        }
    };

    const onScroll = e => {
        const scroller = e.target;
        if (!scroller.classList || !scroller.classList.contains("cal-scroll")) {
            return;
        }
        const own = set.get(scroller);
        if (own !== undefined && Math.abs(scroller.scrollLeft - own) < 1) {
            return;
        }
        set.delete(scroller);
        const a = axis(scroller);
        if (!a) {
            return;
        }
        const hour = leftToHour(a, scroller.scrollLeft);
        positions.set(handle, hour);
        for (const other of root.querySelectorAll(".cal-scroll")) {
            if (other !== scroller) {
                scrollTo(other, hour);
            }
        }
    };

    // Grids that Blazor adds or whose hours change get the stored time; other grids keep their position, so that
    // data updates do not interrupt scrolling.
    const restore = grids => {
        const hour = positions.get(handle);
        if (hour !== undefined) {
            grids.forEach(g => scrollTo(g, hour));
        }
    };

    const changedGrids = records => {
        const grids = new Set();
        for (const record of records) {
            if (record.type === "attributes") {
                const grid = record.target.closest(".cal-scroll");
                if (grid) {
                    grids.add(grid);
                }
                continue;
            }
            for (const node of record.addedNodes) {
                if (node.nodeType !== Node.ELEMENT_NODE) {
                    continue;
                }
                if (node.classList.contains("cal-scroll")) {
                    grids.add(node);
                }
                node.querySelectorAll(".cal-scroll").forEach(g => grids.add(g));
            }
        }
        return grids;
    };

    const observer = new MutationObserver(records => restore(changedGrids(records)));
    observer.observe(root, {
        childList: true, subtree: true, attributes: true, attributeFilter: ["data-from", "data-hours"],
    });
    restore(root.querySelectorAll(".cal-scroll"));

    const slotAt = (x, y) => {
        // Entries lie above the slots and stay hit-testable for their tooltips.
        return document.elementsFromPoint(x, y).find(e => e.classList.contains("cal-slot")) || null;
    };

    const clear = () => root.querySelectorAll(".cal-slot.selected").forEach(s => s.classList.remove("selected"));

    // Contiguous free slots from the start slot towards the target slot, within one row, extended to the minimum duration.
    // A selection cannot start in a "late" slot (beyond the booking horizon) but may cover it after an earlier start.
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
        if (slots[a].classList.contains("late")) {
            state.range = null;
            clear();
            return;
        }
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
        const slot = e.target.closest && e.target.closest(".cal-slot.free:not(.late)");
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
    // Scroll events do not bubble; the capture phase sees those of every day grid.
    root.addEventListener("scroll", onScroll, { capture: true, passive: true });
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
        root.removeEventListener("scroll", onScroll, { capture: true });
        observer.disconnect();
    });
}

export function detach(handle) {
    const remove = handlers.get(handle);
    if (remove) {
        remove();
        handlers.delete(handle);
    }
}

// Page disposed: removes the listeners and the shown time.
export function dispose(handle) {
    detach(handle);
    positions.delete(handle);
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
