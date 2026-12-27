// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_three_partitions_share_documents_in_a_chain(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    const string SecondDocument = "second";

    async Task Establish()
    {
        await Handle(EditAt("q", 13UL));
        await Handle(EditAt("q", 14UL, SecondDocument));
        await Handle(EditAt("r", 15UL, SecondDocument));
    }

    Task Because() => CloseAndRetry();

    [Fact] void should_report_the_first_failed_position_of_each_partition_in_the_chain() =>
        ReportedPositions.ShouldEqual(["p:10", "q:13", "r:15"]);
    [Fact] async Task should_count_each_edit_to_the_first_document_once() => (await Total()).ShouldEqual(3);
    [Fact] async Task should_preserve_both_edits_to_the_second_document() => (await Total(SecondDocument)).ShouldEqual(2);
    [Fact] void should_succeed_on_retry() => RetryFailures.ShouldBeEmpty();
}
