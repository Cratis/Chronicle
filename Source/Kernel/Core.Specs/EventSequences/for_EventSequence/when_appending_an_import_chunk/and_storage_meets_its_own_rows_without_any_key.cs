// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_import_chunk;

public class and_storage_meets_its_own_rows_without_any_key : given.an_event_sequence_with_imports
{
    void Establish() => StorageMeetsItsOwnRows();

    async Task Because() => _chunkResult = await AppendChunk();

    [Fact] void should_settle() => _chunkResult.IsSettled.ShouldBeTrue();
    [Fact] void should_store_each_event_once() => _log.Events.Count.ShouldEqual(3);
    [Fact] void should_write_once() => _writes.ShouldEqual(1);
}
