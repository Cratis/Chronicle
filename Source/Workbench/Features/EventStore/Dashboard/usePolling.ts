// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DependencyList, useEffect, useRef, useState } from 'react';

/**
 * The state of a polled value.
 */
export interface Polled<T> {
    /**
     * The latest value, or undefined until the first poll has completed.
     */
    value: T | undefined;

    /**
     * When the latest value was read.
     */
    updatedAt: Date | undefined;

    /**
     * Whether the latest poll failed. The previous value is kept, so a transient failure does not blank the view.
     */
    failed: boolean;
}

/**
 * Read a value on an interval while the dashboard is visible, for figures without an observable query.
 * @param read Reads the value; a rejected promise marks the poll as failed.
 * @param intervalMilliseconds How long to wait between reads.
 * @param dependencies Restart polling, discarding the previous value, when any of these change.
 * @returns The {@link Polled} state.
 */
export const usePolling = <T>(read: () => Promise<T>, intervalMilliseconds: number, dependencies: DependencyList): Polled<T> => {
    const [state, setState] = useState<Polled<T>>({ value: undefined, updatedAt: undefined, failed: false });
    const readRef = useRef(read);
    readRef.current = read;

    useEffect(() => {
        let cancelled = false;
        let reading = false;
        let refreshAfterRead = false;
        let timer: ReturnType<typeof setTimeout> | undefined;
        setState({ value: undefined, updatedAt: undefined, failed: false });

        const isHidden = () => document.visibilityState === 'hidden';

        const poll = async () => {
            if (cancelled || isHidden()) return;

            reading = true;
            refreshAfterRead = false;
            try {
                const value = await readRef.current();
                if (!cancelled) setState({ value, updatedAt: new Date(), failed: false });
            } catch {
                if (!cancelled) setState(previous => ({ ...previous, failed: true }));
            } finally {
                reading = false;
            }

            if (cancelled || isHidden()) return;
            if (refreshAfterRead) {
                // Visibility returned during a read. Refresh without waiting an interval or overlapping requests.
                void poll();
            } else {
                timer = setTimeout(poll, intervalMilliseconds);
            }
        };

        const onVisibilityChange = () => {
            clearTimeout(timer);
            if (isHidden()) {
                refreshAfterRead = false;
            } else if (reading) {
                refreshAfterRead = true;
            } else {
                void poll();
            }
        };

        document.addEventListener('visibilitychange', onVisibilityChange);
        void poll();

        return () => {
            cancelled = true;
            clearTimeout(timer);
            document.removeEventListener('visibilitychange', onVisibilityChange);
        };
    }, [intervalMilliseconds, ...dependencies]);

    return state;
};
