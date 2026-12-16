// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { rejects } from 'node:assert/strict';
import sinon from 'sinon';
import { it } from 'vitest';
import { Guid } from '@cratis/fundamentals';
import { GetFailedPartitionSummaries } from 'Features/Observation';
import { readFailedPartitionSummaries } from '../readFailedPartitionSummaries';

const scope = { eventStore: 'store', namespace: 'namespace' };
const continuation = Guid.parse('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa');
const first = { id: continuation };
const second = { id: Guid.parse('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb') };

const page = (items: typeof first[], next?: Guid) => ({ isSuccess: true, data: { items, next } });

afterEach(() => sinon.restore());

it('reads all pages in scope for aggregate consumers and starts the next refresh at the head', async () => {
    const query = sinon.stub(GetFailedPartitionSummaries.prototype, 'perform');
    query.onFirstCall().resolves(page([first], continuation) as never);
    query.onSecondCall().resolves(page([second]) as never);
    query.onThirdCall().resolves(page([second]) as never);

    expect(await readFailedPartitionSummaries(scope)).toEqual([first, second]);
    expect(await readFailedPartitionSummaries(scope)).toEqual([second]);
    expect(query.args).toEqual([
        [{ ...scope, limit: 500, after: undefined }],
        [{ ...scope, limit: 500, after: continuation }],
        [{ ...scope, limit: 500, after: undefined }]
    ]);
});

it.each([
    { isSuccess: false },
    page([second], continuation)
])('does not publish partial counts when the summary scan fails or stalls', async invalidPage => {
    const query = sinon.stub(GetFailedPartitionSummaries.prototype, 'perform');
    query.onFirstCall().resolves(page([first], continuation) as never);
    query.onSecondCall().resolves(invalidPage as never);

    await rejects(readFailedPartitionSummaries(scope), Error);
    expect(query.callCount).toBe(2);
});
