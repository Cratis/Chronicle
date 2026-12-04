// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { vi } from 'vitest';
import { a_session, target } from './given/a_session';

describe('when the selection keeps changing', () => {
    let context: a_session;
    const first = target('first');
    const last = target('last');
    const otherRows = Array.from({ length: 37 }, (_, index) => target(`row${index}`));

    beforeEach(async () => {
        context = new a_session();
        [first, ...otherRows, last].forEach(row => context.session.setVisible(row, true));
        context.session.attach();
        await vi.advanceTimersByTimeAsync(30_000); // Two batches have sampled all visible rows.
        context.reads.length = 0;

        for (const row of [last, first, last, first]) {
            context.session.select(row);
            await vi.advanceTimersByTimeAsync(250);
        }
    });
    afterEach(() => context.dispose());

    it('should rotate through and reread all the other visible rows', () =>
        context.reads.should.include.members(otherRows.map(row => row.observerId)));
});
