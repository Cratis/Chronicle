// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, vi } from 'vitest';
import { a_deferred_viewport } from './given/a_deferred_viewport';

describe('when selecting a row whose read was discarded', () => {
    const selected = 'row0';
    let view: a_deferred_viewport;
    let discarded: boolean;

    beforeEach(async () => {
        view = new a_deferred_viewport();
        for (let index = 0; index < 28; index++) view.show(`row${index}`);
        view.session.attach();
        await vi.advanceTimersByTimeAsync(0);

        view.show(selected, false);
        discarded = !(await view.finish(view.reads[0]));
        for (let index = 1; index < 20; index++) await view.finish(view.reads[index]);
        view.show(selected);
        view.select(selected);
    });
    afterEach(() => view.dispose());

    it('should retry the discarded read in the first slot of the next batch', async () => {
        expect(discarded).to.be.true;
        await vi.advanceTimersByTimeAsync(249);
        expect(view.reads.length).to.equal(20);
        await vi.advanceTimersByTimeAsync(1);
        expect(view.reads[20].id).to.equal(selected);
    });

    it('should keep only one result for the selected row in the rotation', async () => {
        await vi.advanceTimersByTimeAsync(250);
        const kept: string[] = [];
        for (let index = 20; index < view.reads.length; index++) {
            const read = view.reads[index];
            if (await view.finish(read)) kept.push(read.id);
        }
        expect(kept.filter(id => id === selected)).to.deep.equal([selected]);
    });
});
