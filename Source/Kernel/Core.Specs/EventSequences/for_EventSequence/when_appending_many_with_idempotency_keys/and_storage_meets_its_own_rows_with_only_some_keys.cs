// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_storage_meets_its_own_rows_with_only_some_keys : given.an_idempotent_batch
{
    void Establish()
    {
        _batchKeys = [new("one"), null, null];
        LookUpStoredKeys();
        StorageMeetsItsOwnRows();
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_succeed() => _batchResult.IsSuccess.ShouldBeTrue();
    [Fact] void should_store_each_event_once() => _log.Events.Count.ShouldEqual(3);
    [Fact] void should_write_once() => _writes.ShouldEqual(1);
    [Fact] async Task should_notify_observers_once() => await _appendedEventsQueues.Received(1).Enqueue(Arg.Any<IEnumerable<AppendedEvent>>());
}
