// Click-and-drag selection of free slots in the booking calendar. Pointer events cover mouse, pen and touch; on touch the
// selection starts after a long press so that swiping still scrolls. Only the final selection is sent to .NET.
const LONG_PRESS_MS = 350;
const MOVE_TOLERANCE_PX = 10;
const handlers = new WeakMap();

export function attach(root, dotnet) {
    detach(root);
    let state = null;
    let timer = null;

    const slotAt = (x, y) => {
        const el = document.elementFromPoint(x, y);
        return el && el.classList.contains("cal-slot") ? el : null;
    };

    const clear = () => root.querySelectorAll(".cal-slot.selected").forEach(s => s.classList.remove("selected"));

    // Contiguous free slots from the start slot towards the target slot, within one row.
    const update = target => {
        if (!state || !target || target.parentElement !== state.track) {
            return;
        }
        const slots = [...state.track.querySelectorAll(".cal-slot")];
        const from = Number(state.start.dataset.i);
        const to = Number(target.dataset.i);
        const step = to >= from ? 1 : -1;
        let last = from;
        for (let i = from; i !== to + step; i += step) {
            const slot = slots.find(s => Number(s.dataset.i) === i);
            if (!slot || !slot.classList.contains("free")) {
                break;
            }
            last = i;
        }
        state.last = last;
        clear();
        const [a, b] = from <= last ? [from, last] : [last, from];
        slots.filter(s => Number(s.dataset.i) >= a && Number(s.dataset.i) <= b).forEach(s => s.classList.add("selected"));
    };

    const begin = slot => {
        state = { track: slot.parentElement, start: slot, last: Number(slot.dataset.i), active: true };
        update(slot);
    };

    const onDown = e => {
        const slot = e.target.closest && e.target.closest(".cal-slot.free");
        if (!slot || !root.contains(slot) || (e.pointerType === "mouse" && e.button !== 0)) {
            return;
        }
        if (e.pointerType === "touch") {
            state = { track: slot.parentElement, start: slot, last: Number(slot.dataset.i), active: false, x: e.clientX, y: e.clientY };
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
        if (state && state.active) {
            const resourceId = Number(state.track.dataset.resource);
            const first = Number(state.start.dataset.i);
            const last = state.last;
            state = null;
            dotnet.invokeMethodAsync("Select", resourceId, first, last).finally(clear);
            return;
        }
        state = null;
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

    root.addEventListener("pointerdown", onDown);
    window.addEventListener("pointermove", onMove);
    window.addEventListener("pointerup", onUp);
    window.addEventListener("pointercancel", cancel);
    root.addEventListener("touchmove", onTouchMove, { passive: false });
    handlers.set(root, () => {
        root.removeEventListener("pointerdown", onDown);
        window.removeEventListener("pointermove", onMove);
        window.removeEventListener("pointerup", onUp);
        window.removeEventListener("pointercancel", cancel);
        root.removeEventListener("touchmove", onTouchMove);
    });
}

export function detach(root) {
    const remove = root && handlers.get(root);
    if (remove) {
        remove();
        handlers.delete(root);
    }
}
