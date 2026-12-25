// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Identifies how much an observer has to replay for a requested partition repair.
/// </summary>
public enum PartitionRepairScope
{
    /// <summary>
    /// The replay of the partition is enough.
    /// </summary>
    Partition = 0,

    /// <summary>
    /// The whole observer has to be replayed.
    /// </summary>
    WholeObserver = 1
}
