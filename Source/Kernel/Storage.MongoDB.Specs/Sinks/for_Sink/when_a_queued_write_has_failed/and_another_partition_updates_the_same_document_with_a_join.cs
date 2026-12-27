// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

/// <summary>
/// The flush before the join sends the rejected edit after the event has read the shared document.
/// </summary>
/// <param name="fixture">The MongoDB server to run against.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_partition_updates_the_same_document_with_a_join(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    async Task Because()
    {
        await HandleWithJoin(EditAt("q", 13UL));
        await CloseAndRetry();
    }

    [Fact] async Task should_count_each_edit_once() => (await Total()).ShouldEqual(3);
    [Fact] void should_retry_the_other_partition_from_its_edit() => ReportedPositions.ShouldEqual(["p:10", "q:13"]);
    [Fact] void should_succeed_on_retry() => RetryFailures.ShouldBeEmpty();
}
