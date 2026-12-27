// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;

/// <summary>
/// Queues two events for the same document. The server rejects the first without attempting the second.
/// </summary>
public class a_sink_with_a_rejected_shared_write : a_sink_with_gated_bulk_writes
{
    protected const string Owner = "owner";

    async Task Establish()
    {
        _holdFirstFlush = false;
        _rejectNextBatch = true;
        await _sink.BeginBulk();
        await QueueEvent(Owner, _firstKey, _firstKey, 1UL, 1);
        await QueueEvent(Owner, _secondKey, _firstKey, 2UL, 2);
    }

    protected async Task<FailedPartition> ReportDependentFailure() =>
        (await _sink.FlushBulk()).FailedPartitions.Single(failure => failure.EventSourceId == _secondKey);
}
