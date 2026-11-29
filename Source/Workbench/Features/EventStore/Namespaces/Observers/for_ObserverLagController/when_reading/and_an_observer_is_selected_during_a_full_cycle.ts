// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { a_controller, target } from '../given/a_controller';

describe('when an observer is selected during a full cycle', () => {
    let context: a_controller;

    beforeEach(async () => {
        context = new a_controller();
        context.show(...Array.from({ length: 50 }, (_, index) => target(`o${index}`)));
        context.controller.refresh();
        context.controller.select(target('elsewhere'));
        for (let index = 0; index < context.reads.length; index++) await context.complete(index);
    });

    it('should read every queued row within the cycle budget', () =>
        context.requestedIds.should.deep.equal(Array.from({ length: 20 }, (_, index) => `o${index}`)));

    it('should read an unqueued selection first in the next cycle', () => {
        context.controller.refresh();
        context.requestedIds[20].should.equal('elsewhere');
    });
});

describe('when a queued observer is selected during a full cycle', () => {
    let context: a_controller;

    beforeEach(async () => {
        context = new a_controller();
        context.show(...Array.from({ length: 20 }, (_, index) => target(`o${index}`)));
        context.controller.refresh();
        context.controller.refresh({ target: target('o19') });
        await context.complete(0);
    });

    it('should read the selection as soon as a read slot opens', () => context.requestedIds[4].should.equal('o19'));
});
