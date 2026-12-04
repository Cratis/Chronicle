// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { vi } from 'vitest';
import { a_session, target } from './given/a_session';

describe('when the viewport keeps changing before a measurement expires', () => {
    let context: a_session;
    const validityMs = 2_001;

    beforeEach(async () => {
        context = new a_session();
        context.validityMs = validityMs;
        context.session.setVisible(target('measured'), true);
        context.session.attach();
        await context.settle();
        context.session.setVisible(target('measured'), false);
    });
    afterEach(() => context.dispose());

    it('should wake just after the cached measurement expires, between batch and clock wakes', async () => {
        const expiresAt = Date.now() + validityMs;
        for (let elapsed = 0; elapsed < 2_000; elapsed += 100) {
            context.session.setVisible(target('passing'), true);
            context.session.setVisible(target('passing'), false);
            await vi.advanceTimersByTimeAsync(100);
        }

        await vi.advanceTimersByTimeAsync(2);
        context.session.now.should.equal(expiresAt + 1);
    });
});
