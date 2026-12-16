// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { type Guid } from '@cratis/fundamentals';
import { GetFailedPartitionSummaries, type FailedPartitionListItem, type GetFailedPartitionSummariesParameters } from 'Features/Observation';

type Scope = Pick<GetFailedPartitionSummariesParameters, 'eventStore' | 'namespace'>;

// Aggregate consumers need all rows for correct counts. Each refresh restarts at the head;
// continuing an earlier scan would miss failures inserted behind its cursor.
export const readFailedPartitionSummaries = async (scope: Scope): Promise<FailedPartitionListItem[]> => {
    const query = new GetFailedPartitionSummaries();
    const items: FailedPartitionListItem[] = [];
    const cursors = new Set<string>();
    let after: Guid | undefined;
    do {
        const result = await query.perform({ ...scope, after, limit: 500 });
        if (!result.isSuccess) throw new Error('Failed to read failed partition summaries');
        items.push(...result.data.items);
        after = result.data.next;
        if (after) {
            const cursor = after.toString();
            if (cursors.has(cursor)) throw new Error('Failed partition summary cursor did not advance');
            cursors.add(cursor);
        }
    } while (after);
    return items;
};
