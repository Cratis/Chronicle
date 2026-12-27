// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_another_partition_read_the_document_before_the_failure(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    async Task Because()
    {
        await HandleWhileTheWindowIsFlushed(EditAt("q", 13UL));
        await CloseAndRetry();
    }

    [Fact] async Task should_count_each_edit_once() => (await Total()).ShouldEqual(3);
    [Fact] void should_retry_the_other_partition_from_its_edit() => ReportedPositions.ShouldEqual(["p:10", "q:13"]);
    [Fact] void should_succeed_on_retry() => RetryFailures.ShouldBeEmpty();
}
