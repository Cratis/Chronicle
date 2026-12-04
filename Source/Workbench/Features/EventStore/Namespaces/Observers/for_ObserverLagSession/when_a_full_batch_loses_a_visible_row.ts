// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { vi } from 'vitest';
import { a_deferred_viewport } from './given/a_deferred_viewport';

describe('when a full lag batch loses a visible row', () => {
    let view: a_deferred_viewport;
    const rows = Array.from({ length: 21 }, (_, index) => `row${index}`);

    beforeEach(async () => {
        view = new a_deferred_viewport();
        rows.forEach(id => view.show(id));
        view.session.attach();
        await vi.advanceTimersByTimeAsync(0);
        view.show('row19', false);
        view.select('row20');
        await vi.advanceTimersByTimeAsync(250);
    });
    afterEach(() => view.dispose());

    it('should read the new selection as soon as a reader slot opens at 250 ms', async () => {
        await view.finish(view.reads[0]);
        view.reads[4]?.id.should.equal('row20');
        view.reads.filter(read => read.id === 'row20').length.should.equal(1);
    });

    it('should finish reading all 20 remaining rows without waiting for a poll', async () => {
        for (let index = 0; index < view.reads.length; index++) await view.finish(view.reads[index]);
        view.reads.map(read => read.id).should.have.members(rows.filter(id => id !== 'row19'));
    });
});

describe('when the batch budget is spent before selecting an unread row', () => {
    let view: a_deferred_viewport;

    beforeEach(async () => {
        view = new a_deferred_viewport();
        for (let index = 0; index < 24; index++) view.show(`row${index}`);
        view.session.attach();
        await vi.advanceTimersByTimeAsync(0);
        for (let index = 0; index < 20; index++) await view.finish(view.reads[index]);
        view.select('row23');
    });
    afterEach(() => view.dispose());

    it('should resume with the selected row at the rate limit, then finish the rotation', async () => {
        await vi.advanceTimersByTimeAsync(249);
        view.reads.length.should.equal(20);
        await vi.advanceTimersByTimeAsync(1);
        view.reads.slice(20).map(read => read.id).should.deep.equal(['row23', 'row20', 'row21', 'row22']);
    });
});
