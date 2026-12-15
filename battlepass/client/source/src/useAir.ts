import { useSyncExternalStore } from 'react';

// Volt adds theme stylesheets to the head and removes them when the player returns to AIR.
const isAir = () => !document.head.querySelector('link[data-volt-theme]');

const subscribe = (notify: () => void) => {
    const observer = new MutationObserver(notify);

    observer.observe(document.head, { childList: true });

    return () => observer.disconnect();
};

export const useAir = () => useSyncExternalStore(subscribe, isAir);
