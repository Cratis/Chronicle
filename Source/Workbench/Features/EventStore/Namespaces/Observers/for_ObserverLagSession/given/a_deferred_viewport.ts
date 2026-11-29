// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { vi } from 'vitest';
import { ObserverLag } from 'Features/Observation';
import { ObserverLagSession } from '../../ObserverLagSession';
import { target } from './a_session';

interface Read {
    id: string;
    allowed: boolean;
    finish: (sample: ObserverLag) => void;
}

/** Tracks what the view actually wanted at each request, without inspecting the controller. */
export class a_deferred_viewport {
    readonly reads: Read[] = [];
    readonly pending = new Set<Read>();
    readonly visible = new Set<string>();
    selected: string | undefined;
    readonly session = new ObserverLagSession({
        onChange: () => {},
        visibility: { isHidden: () => false, subscribe: () => () => {} },
        reader: readTarget => new Promise(resolve => {
            const id = readTarget.observerId;
            const allowed = this.visible.has(id) || id === this.selected;
            const read = { id, allowed, finish: resolve };
            this.pending.add(read);
            this.reads.push(read);
        })
    });

    constructor() {
        vi.useFakeTimers();
        vi.setSystemTime(0);
    }

    show(id: string, visible = true) {
        if (visible) this.visible.add(id);
        else this.visible.delete(id);
        this.session.setVisible(target(id), visible);
    }

    select(id: string) {
        this.selected = id;
        this.session.select(target(id));
    }

    async finish(read: Read) {
        this.pending.delete(read);
        const sample = new ObserverLag();
        read.finish(sample);
        await Promise.resolve();
        await Promise.resolve();
        return this.session.lagFor(target(read.id)) === sample;
    }

    dispose() {
        this.session.detach();
        vi.useRealTimers();
    }
}
