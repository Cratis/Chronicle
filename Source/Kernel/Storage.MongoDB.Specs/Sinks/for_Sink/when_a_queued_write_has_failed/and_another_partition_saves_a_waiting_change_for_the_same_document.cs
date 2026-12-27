// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

/// <summary>
/// One event writes two documents: the edit of another document is queued, and the change waiting for the shared document is
/// computed from the rejected edit. Neither may stay behind alone, and the waiting change is kept until it has been written.
/// </summary>
/// <param name="fixture">The MongoDB server to run against.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_partition_saves_a_waiting_change_for_the_same_document(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    async Task Because()
    {
        await HandleWithWaitingChange(EditAt("q", 13UL, "other"));
        await CloseAndRetry();
    }

    [Fact] async Task should_count_the_waiting_change_and_each_edit_once() => (await Total()).ShouldEqual(3);
    [Fact] async Task should_count_the_edit_to_the_other_document_once() => (await Total("other")).ShouldEqual(1);
    [Fact] void should_retry_the_other_partition_from_its_edit() => ReportedPositions.ShouldEqual(["p:10", "q:13"]);
    [Fact] void should_succeed_on_retry() => RetryFailures.ShouldBeEmpty();
}
