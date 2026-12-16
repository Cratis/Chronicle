// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { type FailedPartitionListItem } from 'Features/Observation';
import { FailedPartitionStatus } from './FailedPartitionStatus';

export const getFailedPartitionStatus = (
    failedPartition: Pick<FailedPartitionListItem, 'isResolved'> & Partial<Pick<FailedPartitionListItem, 'isQuarantined'>>,
): FailedPartitionStatus => {
    if (failedPartition.isResolved) return FailedPartitionStatus.Resolved;
    if (failedPartition.isQuarantined === true) return FailedPartitionStatus.Quarantined;
    if (failedPartition.isQuarantined === false) return FailedPartitionStatus.Failed;

    return FailedPartitionStatus.Unknown;
};
