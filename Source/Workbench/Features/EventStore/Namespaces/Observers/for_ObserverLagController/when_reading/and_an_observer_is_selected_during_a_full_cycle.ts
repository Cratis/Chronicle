// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { a_controller, target } from '../given/a_controller';

describe('when an observer is selected before the batch has drained', () => {
    let context: a_controller;

    beforeEach(async () => {
        context = new a_controller();
        context.show(...Array.from({ length: 50 }, (_, index) => target(`o${index}`)));
        context.controller.refresh();
        context.controller.select(target('elsewhere'));
        for (let index = 0; index < context.reads.length; index++) await context.complete(index);
    });

    it('should read the selection first when a slot opens without exceeding the 20-read budget', () => {
        context.requestedIds[4].should.equal('elsewhere');
        context.reads.length.should.equal(20);
    });

    it('should read the remaining visible rows before repeating any reads', () => {
        context.controller.refresh();
        context.requestedIds.slice(20).should.deep.equal(['o19', 'o20', 'o21', 'o22']);
    });
});

describe('when a visible observer is selected during a batch', () => {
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
