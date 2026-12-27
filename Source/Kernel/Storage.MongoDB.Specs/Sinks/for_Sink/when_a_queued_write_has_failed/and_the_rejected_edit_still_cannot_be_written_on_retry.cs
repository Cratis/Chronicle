// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_the_rejected_edit_still_cannot_be_written_on_retry(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    Task Establish() => Handle(EditAt("q", 13UL));

    Task Because() => CloseAndRetry(removeValidator: false);

    [Fact] void should_retry_the_other_partition_from_its_edit() => ReportedPositions.ShouldEqual(["p:10", "q:13"]);
    [Fact] void should_only_fail_the_partition_with_the_rejected_edit_on_retry() => RetryFailures.ShouldEqual(["p"]);
    [Fact] async Task should_store_the_other_edits_without_the_rejected_one() => (await Total()).ShouldEqual(2);
}
