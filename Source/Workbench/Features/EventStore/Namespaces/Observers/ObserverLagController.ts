// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { type ObserverLag } from 'Features/Observation';
import { expiryOf } from './observerLagPresentation';

/** Identifies one observer by everything that scopes it; an observer id alone is not unique. */
export interface ObserverLagTarget {
    eventStore: string;
    namespace: string;
    eventSequenceId: string;
    observerId: string;
}

/** Reads the sampled measurement of one observer. Resolves undefined when it could not be read; never a made-up measurement. */
export type ObserverLagReader = (target: ObserverLagTarget, signal: AbortSignal) => Promise<ObserverLag | undefined>;

export interface ObserverLagControllerOptions {
    reader: ObserverLagReader;

    /** Called when a measurement arrived and what is shown may have changed. */
    onChange: () => void;

    /** Called after a reader slot is freed, even if the measurement was discarded. */
    onReadSettled?: () => void;

    /** The most observers read in one rate-limited batch, including the selected observer. */
    maxPerCycle?: number;

    /** The most reads outstanding at once, aborted ones included until they settle. */
    maxOutstanding?: number;

    /** The most measurements remembered; observers that are not on screen are forgotten first. */
    maxEntries?: number;
}

/** The key that identifies a target in every map of the controller. */
export const observerLagKey = (target: ObserverLagTarget) =>
    JSON.stringify([target.eventStore, target.namespace, target.eventSequenceId, target.observerId]);

interface RotationState {
    visible: ReadonlyMap<string, ObserverLagTarget>;
    selectedKey: string | undefined;
    readInCycle: ReadonlySet<string>;
    inFlight: ReadonlyMap<string, AbortController>;
}

/** Selection first, then viewport order. Budget and reader slots limit starts, not membership in the rotation. */
function nextReads(state: RotationState, capacity: number): string[] {
    if (capacity <= 0) return [];

    const wanted = new Set<string>();
    if (state.selectedKey) wanted.add(state.selectedKey);
    for (const key of state.visible.keys()) wanted.add(key);

    return [...wanted].filter(key => !state.readInCycle.has(key) && !state.inFlight.has(key)).slice(0, capacity);
}

/**
 * Reads the sampled lag of the observers a view shows, a bounded number at a time. It is created per mounted view and
 * disposed with it; a read that finishes after that, or for an observer no longer shown, is discarded.
 */
export class ObserverLagController {
    private readonly reader: ObserverLagReader;
    private readonly onChange: () => void;
    private readonly onReadSettled: (() => void) | undefined;
    private readonly maxPerBatch: number;
    private readonly maxOutstanding: number;
    private readonly maxEntries: number;

    private readonly cache = new Map<string, ObserverLag | undefined>();
    private readonly visible = new Map<string, ObserverLagTarget>();
    private readonly inFlight = new Map<string, AbortController>();
    private rotation: Set<string> | undefined;
    private selected: ObserverLagTarget | undefined;
    private remainingInBatch = 0;
    private paused = false;
    private disposed = false;

    constructor(options: ObserverLagControllerOptions) {
        this.reader = options.reader;
        this.onChange = options.onChange;
        this.onReadSettled = options.onReadSettled;
        this.maxPerBatch = options.maxPerCycle ?? 20;
        this.maxOutstanding = options.maxOutstanding ?? 4;
        this.maxEntries = options.maxEntries ?? 200;
    }

    /** True while a reader slot is occupied. */
    get isBusy() {
        return this.inFlight.size > 0;
    }

    /** The rotation has more work, exhausted this batch, and can use a new batch as soon as it is due. */
    get needsBatch() {
        if (this.paused || this.remainingInBatch !== 0) return false;
        return this.plannedReads(this.freeSlots).length > 0;
    }

    private get freeSlots() {
        return this.maxOutstanding - this.inFlight.size;
    }

    private get selectedKey() {
        return this.selected ? observerLagKey(this.selected) : undefined;
    }

    /** The last measurement read for the target, or undefined when none has been, or the read failed. */
    get(target: ObserverLagTarget): ObserverLag | undefined {
        return this.cache.get(observerLagKey(target));
    }

    /** Whether a read for the target has completed, failed reads included. */
    hasResult(target: ObserverLagTarget): boolean {
        return this.cache.has(observerLagKey(target));
    }

    /** Records that a target scrolled into or out of view. Starts nothing; call {@link refresh}. */
    setVisible(target: ObserverLagTarget, isVisible: boolean) {
        const key = observerLagKey(target);
        if (isVisible) this.visible.set(key, target);
        else this.visible.delete(key);
    }

    /** Selects the target the detail shows, starting it ahead of other work when a slot is available. */
    select(target: ObserverLagTarget | undefined) {
        this.setSelection(target);
        if (!target) return;

        if (this.rotation) this.pump();
        else this.refresh();
    }

    /** Records selection before completions can refill reader slots; opens no new batch. */
    setSelection(target: ObserverLagTarget | undefined) {
        if (this.disposed) return;

        const previous = this.selectedKey;
        this.selected = target;
        if (previous && !this.isWanted(previous)) this.inFlight.get(previous)?.abort();
    }

    /** Stops reading while the page is hidden. Resuming starts nothing; the owner asks for a refresh when it wants one. */
    setPaused(paused: boolean) {
        if (this.paused === paused || this.disposed) return;
        this.paused = paused;
        if (paused) {
            this.rotation = undefined;
            this.remainingInBatch = 0;
            this.inFlight.forEach(controller => controller.abort());
        }
    }

    /** Runs work at a rate-limited tick. Returns whether this opened a batch, possibly within an existing rotation. */
    refresh(selection?: { target: ObserverLagTarget | undefined }): boolean {
        if (this.disposed || this.paused) return false;

        if (selection) this.setSelection(selection.target);
        this.rotation ??= new Set();
        const openBatch = this.needsBatch;
        if (openBatch) this.remainingInBatch = this.maxPerBatch;
        this.pump();
        return openBatch;
    }

    /** The measurement expiries not yet passed, earliest first, so a view can wake when one stops describing the observer. */
    nextExpiryAfter(nowMs: number): number | undefined {
        const expiries = [...this.cache.values()]
            .map(lag => (lag ? expiryOf(lag) : Number.NaN))
            .filter(expiry => expiry >= nowMs);
        return expiries.length === 0 ? undefined : Math.min(...expiries);
    }

    /** Aborts what is outstanding and forgets everything; nothing that finishes afterwards is kept. */
    dispose() {
        this.disposed = true;
        this.rotation = undefined;
        this.inFlight.forEach(controller => controller.abort());
        this.cache.clear();
        this.visible.clear();
        this.selected = undefined;
    }

    private isWanted(key: string) {
        return key === this.selectedKey || this.visible.has(key);
    }

    private plannedReads(capacity: number) {
        if (!this.rotation) return [];

        return nextReads({
            visible: this.visible,
            selectedKey: this.selectedKey,
            readInCycle: this.rotation,
            inFlight: this.inFlight
        }, capacity);
    }

    private pump() {
        if (!this.rotation || this.paused) return;

        const capacity = Math.min(this.freeSlots, this.remainingInBatch);
        for (const key of this.plannedReads(capacity)) {
            this.remainingInBatch--;
            this.start(key);
        }
        if (this.isBusy || this.plannedReads(1).length > 0) return;

        this.rotation = undefined;
        this.remainingInBatch = 0;
    }

    private start(key: string) {
        const target = key === this.selectedKey ? this.selected! : this.visible.get(key)!;
        const controller = new AbortController();
        this.inFlight.set(key, controller);

        // An aborted read still occupies its reader slot until it settles.
        this.reader(target, controller.signal)
            .catch(() => undefined)
            .then(lag => this.complete(key, controller.signal, lag));
    }

    private complete(key: string, signal: AbortSignal, lag: ObserverLag | undefined) {
        this.inFlight.delete(key);
        if (this.disposed) return;

        if (!signal.aborted && this.isWanted(key)) {
            this.rotation?.add(key);
            this.cache.delete(key);
            this.cache.set(key, lag);
            this.evict(key);
            this.onChange();
        }

        this.pump();
        this.onReadSettled?.();
    }

    /** Keeps the cache within its cap: the least recently read go first, those not on screen before those that are. */
    private evict(newest: string) {
        const evictable = [...this.cache.keys()].filter(key => key !== newest);
        const order = [...evictable.filter(key => !this.isWanted(key)), ...evictable.filter(key => this.isWanted(key))];
        for (const key of order) {
            if (this.cache.size <= this.maxEntries) return;
            this.cache.delete(key);
        }
    }
}
