window.Format = (() => {
    'use strict';
    const startOfDay = date => new Date(date.getFullYear(), date.getMonth(), date.getDate());
    const daysAgo = date => Math.round((startOfDay(new Date()) - startOfDay(date)) / 86400000);

    const time = iso => new Date(iso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });

    function day(iso) {
        const date = new Date(iso);
        const days = daysAgo(date);
        if (days === 0) return 'Today';
        if (days === 1) return 'Yesterday';
        if (days < 7) return date.toLocaleDateString([], { weekday: 'long' });
        return date.toLocaleDateString();
    }

    return {
        time,
        day,
        shortDate: iso => (daysAgo(new Date(iso)) === 0 ? time(iso) : day(iso)),
        lastSeen: iso => `last seen ${day(iso).toLowerCase()} at ${time(iso)}`,
        initials: name => name.split(' ').slice(0, 2).map(word => [...word][0].toUpperCase()).join(''),
        hue: id => [...id].reduce((hash, c) => (hash * 31 + c.charCodeAt(0)) % 360, 7),
    };
})();
