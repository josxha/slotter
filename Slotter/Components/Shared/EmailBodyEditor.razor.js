// Email template page: loads the HTML editor script on demand and inserts placeholders at the caret of the subject.

export function loadScript(src) {
    if (document.querySelector(`script[data-slotter-src="${src}"]`)) {
        return window.Radzen ? Promise.resolve() : new Promise(resolve => document.querySelector(`script[data-slotter-src="${src}"]`).addEventListener('load', () => resolve()));
    }

    return new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = src;
        script.dataset.slotterSrc = src;
        script.onload = () => resolve();
        script.onerror = () => reject(new Error(`Could not load ${src}`));
        document.head.appendChild(script);
    });
}

// Inserts text at the caret of the input inside container (a MudTextField has no caret API) and returns the new value.
export function insertAtCaret(container, text) {
    const input = container.querySelector('input, textarea');
    const start = input.selectionStart ?? input.value.length;
    const end = input.selectionEnd ?? start;
    input.setRangeText(text, start, end, 'end');
    input.focus();
    return input.value;
}
