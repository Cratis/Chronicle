// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { a_controller, target } from '../given/a_controller';

const rows = Array.from({ length: 20 }, (_, index) => target(`o${index}`));

describe('when the selection changes during a rotation of cached rows', () => {
    let context: a_controller;
    let nextRead: number;

    beforeEach(async () => {
        context = new a_controller();
        context.show(...rows);
        context.controller.refresh();
        for (let index = 0; index < context.reads.length; index++) await context.complete(index);
        nextRead = context.reads.length;

        context.controller.refresh({ target: rows[0] });
        for (const selected of [rows[1], rows[0]]) {
            // Settle one wave, but leave further reads outstanding and queued during the selection change.
            for (let index = 0; index < 4; index++) await context.complete(nextRead++);
            context.controller.refresh({ target: selected });
        }
        for (; nextRead < context.reads.length; nextRead++) await context.complete(nextRead);
    });

    it('should refresh every visible row exactly once before the rotation drains', () =>
        context.requestedIds.slice(rows.length).should.have.members(rows.map(row => row.observerId)));
});
