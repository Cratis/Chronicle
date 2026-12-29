// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately.given;

/// <summary>
/// Another writer fills the batch that holds an event of the event source, and the batch is still being written when the event
/// source is written to immediately. The write of the buffered event fails.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
public class a_failing_flush_started_by_another_writer(MongoDBFixture fixture) : two_events_of_one_event_source(fixture)
{
    protected FailedPartition[] _failuresOfTheOtherWriter;

    async Task Establish()
    {
        _holdFirstBatch = true;
        await RejectDuplicateCounts();
        await BufferTheFirstEvent();
        await QueueOtherWritesBelowThreshold();
    }

    protected async Task DuringTheFlush(Func<Task> write)
    {
        var otherWriter = ReachThreshold();
        await _batchStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var immediate = write();
        _releaseBatch.SetResult();
        _failuresOfTheOtherWriter = (await otherWriter).ToArray();
        await immediate;
    }
}
