// Loaded in <head>, so that the saved theme applies before the first paint.
window.Theme = (() => {
    'use strict';
    const root = document.documentElement;
    let saved = null;
    try { saved = localStorage.getItem('theme'); } catch { /* storage is blocked */ }
    root.dataset.theme = saved || (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');

    return {
        toggle() {
            root.dataset.theme = root.dataset.theme === 'dark' ? 'light' : 'dark';
            try { localStorage.setItem('theme', root.dataset.theme); } catch { /* storage is blocked */ }
        },
    };
})();
