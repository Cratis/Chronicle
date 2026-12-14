// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { QueryResult } from '@cratis/arc/queries';
import { a_dashboard } from './given/a_dashboard';

describe('when polling dashboard health as visibility changes', () => {
    let context: a_dashboard;

    beforeEach(() => { context = new a_dashboard(); });
    afterEach(() => context.dispose());

    it('should make one count request for all namespaces on each visible poll and none while hidden', async () => {
        context.setVisibility('hidden');
        context.render();
        await context.poll(30_000);
        context.partitions.mock.calls.should.have.lengthOf(0);

        context.setVisibility('visible');
        context.partitions.mock.calls.should.deep.equal([[{ eventStore: 'the-store' }]]);
        await context.settle();
        await context.poll();
        context.partitions.mock.calls.should.have.lengthOf(2);

        context.setVisibility('hidden');
        await context.poll(30_000);
        context.partitions.mock.calls.should.have.lengthOf(2);
    });

    it('should refresh after an outstanding read finishes if visibility returned during the read', async () => {
        let finish!: () => void;
        context.partitions.mockImplementationOnce(() => new Promise(resolve => {
            finish = () => resolve(QueryResult.empty([]));
        }));
        context.render();

        context.setVisibility('hidden');
        context.setVisibility('visible');
        await context.poll();
        context.partitions.mock.calls.should.have.lengthOf(1);

        finish();
        await context.settle();
        context.partitions.mock.calls.should.have.lengthOf(2);
    });
});
