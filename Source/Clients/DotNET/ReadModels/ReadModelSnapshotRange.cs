// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.ReadModels;

/// <summary>Range and paging options for a read model snapshot query.</summary>
/// <param name="From">The inclusive lower bound on the first event in each returned snapshot.</param>
/// <param name="To">The inclusive upper bound on events to fold.</param>
/// <param name="Limit">The number of snapshots to request, subject to the kernel's maximum.</param>
/// <param name="ContinuationToken">The token returned by the previous page for the same range.</param>
public record ReadModelSnapshotRange(
    EventSequenceNumber? From = null,
    EventSequenceNumber? To = null,
    int? Limit = null,
    ReadModelSnapshotContinuationToken? ContinuationToken = null);
