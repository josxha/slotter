// Wiki page form: loads the HTML editor script on demand (shared with the email template editor through the data attribute).

export function loadScript(src) {
    const existing = document.querySelector(`script[data-slotter-src="${src}"]`);
    if (existing) {
        return window.Radzen ? Promise.resolve() : new Promise(resolve => existing.addEventListener('load', () => resolve()));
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
