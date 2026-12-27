// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_two_more_edits_follow_in_the_failed_partition(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    async Task Establish()
    {
        await DrainWith(EditAt("q", 13UL, "unrelated"), "unrelated");
        await Handle(EditAt("p", 11UL, note: "note-2"));
        await Handle(EditAt("p", 12UL, note: "note-2"));
    }

    Task Because() => CloseAndRetry();

    [Fact] async Task should_count_each_edit_once() => (await Total()).ShouldEqual(4);
    [Fact] async Task should_count_only_the_three_edits_to_the_second_note() => (await EditsTo("note-2")).ShouldEqual(3);
    [Fact] void should_succeed_on_retry() => RetryFailures.ShouldBeEmpty();
}
