// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { usePolling } from '../../Dashboard/usePolling';
import { readFailedPartitionSummaries } from './readFailedPartitionSummaries';

export const useFailedPartitionSummaries = (eventStore: string, namespace: string) => {
    const result = usePolling(async () => ({
        eventStore,
        namespace,
        rows: eventStore && namespace ? await readFailedPartitionSummaries({ eventStore, namespace }) : []
    }), 10_000, [eventStore, namespace]);
    const value = result.value;
    const matchesScope = value?.eventStore === eventStore && value.namespace === namespace;
    return { rows: matchesScope ? value.rows : undefined, failed: result.failed };
};
