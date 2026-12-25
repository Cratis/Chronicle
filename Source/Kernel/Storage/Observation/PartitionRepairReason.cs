// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Identifies why the replay of a partition was requested.
/// </summary>
public enum PartitionRepairReason
{
    /// <summary>
    /// The replay was requested without the content of an event having changed, for example by an operator.
    /// </summary>
    Requested = 0,

    /// <summary>
    /// The content of an event in the partition was changed by a redaction or a revision.
    /// </summary>
    ContentChanged = 1
}
