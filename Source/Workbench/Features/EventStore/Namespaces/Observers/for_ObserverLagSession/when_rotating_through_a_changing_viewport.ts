// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it, vi } from 'vitest';
import { a_deferred_viewport } from './given/a_deferred_viewport';

const permanent = Array.from({ length: 140 }, (_, index) => `row${index}`);

const seededRandom = (seed: number) => (size: number) => {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return Math.floor(seed / 2 ** 32 * size);
};

/** A single rotation, kept open by more permanent rows than the generated events can finish. */
class rotation_model {
    readonly view = new a_deferred_viewport();
    private readonly inFlight = new Set<string>();
    private readonly kept = new Set<string>();
    private observed = 0;

    async start() {
        permanent.forEach(id => this.view.show(id));
        this.view.session.attach();
        await this.tick(0);
    }

    async tick(milliseconds: number) {
        await vi.advanceTimersByTimeAsync(milliseconds);
        this.observe();
    }

    async completeOne(index: number) {
        const read = [...this.view.pending][index];
        if (!read) return;

        this.inFlight.delete(read.id);
        if (await this.view.finish(read)) {
            expect(this.kept.has(read.id), `second retained result for ${read.id}`).to.be.false;
            this.kept.add(read.id);
        }
        this.observe();
    }

    observe() {
        for (; this.observed < this.view.reads.length; this.observed++) {
            const { id, allowed } = this.view.reads[this.observed];
            expect(allowed, `eligibility of ${id}`).to.be.true;
            expect(this.hasRead(id), `request already pending or retained for ${id}`).to.be.false;
            if (this.unreadSelection) expect(id, 'next available read').to.equal(this.unreadSelection);
            this.inFlight.add(id);
        }
        expect(this.view.pending.size).to.be.at.most(4);
    }

    private hasRead(id: string) {
        return this.inFlight.has(id) || this.kept.has(id);
    }

    get unreadSelection() {
        const selected = this.view.selected;
        return selected && !this.hasRead(selected) ? selected : undefined;
    }

    async checkNextSlot() {
        const selection = this.view.pending.size < 4 ? this.unreadSelection : undefined;
        await this.tick(250);
        if (selection) expect(this.hasRead(selection), `rate-limited slot for ${selection}`).to.be.true;
    }

    async finishRotation() {
        const visible = [...this.view.visible];
        for (let batch = 0; batch < 10; batch++) {
            while (this.view.pending.size) await this.completeOne(0);
            if (visible.every(id => this.kept.has(id)) && !this.unreadSelection) break;
            await this.checkNextSlot();
        }
        expect([...this.kept]).to.include.members(visible);
        expect(this.unreadSelection).to.be.undefined;
    }
}

describe('when rotating through a changing viewport', () => {
    it.each([19, 4314, 86])('should obey the read model at every step (seed %i)', async seed => {
        const model = new rotation_model();
        const random = seededRandom(seed);
        try {
            await model.start();
            for (let step = 0; step < 120; step++) {
                const id = `passing${random(8)}`;
                switch (random(4)) {
                    case 0: model.view.show(id, !model.view.visible.has(id)); break;
                    case 1: model.view.select(`selected${random(12)}`); break;
                    case 2: await model.completeOne(random(Math.max(1, model.view.pending.size))); break;
                    default: await model.checkNextSlot();
                }
                model.observe();
            }
            await model.finishRotation();
        } finally {
            model.view.dispose();
        }
    });
});
