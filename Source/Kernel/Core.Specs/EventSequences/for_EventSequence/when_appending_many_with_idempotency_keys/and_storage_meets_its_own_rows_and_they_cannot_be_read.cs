// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_storage_meets_its_own_rows_and_they_cannot_be_read : given.an_idempotent_batch
{
    void Establish()
    {
        _batchKeys = [new("one"), null, null];
        LookUpStoredKeys();
        StorageMeetsItsOwnRows();
        _eventSequenceStorage.ReadBackAppend(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CancellationToken>()).ThrowsAsync(new given.SimulatedStorageError());
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_report_an_unknown_outcome() => _batchResult.Result.Errors.ShouldContainOnly(AppendError.AppendOutcomeUnknown);
    [Fact] void should_not_append_again() => _writes.ShouldEqual(1);
    [Fact] void should_store_each_event_once() => _log.Events.Count.ShouldEqual(3);
}
