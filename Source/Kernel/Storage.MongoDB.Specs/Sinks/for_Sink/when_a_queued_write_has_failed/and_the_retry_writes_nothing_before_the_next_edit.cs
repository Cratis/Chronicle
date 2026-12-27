// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

/// <summary>
/// The failed partition is retried in the open window and its event has nothing left to write. The partition has caught up, so
/// its next edit is accepted.
/// </summary>
/// <param name="fixture">The MongoDB server to run against.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_retry_writes_nothing_before_the_next_edit(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    async Task Because()
    {
        await Flush();
        await ValidateWith(new BsonDocument());
        await HandleWithoutWriting(EditAt("p", 10UL, note: "note-2"));
        await Handle(EditAt("p", 11UL));
        Record(await EndBulk());
    }

    [Fact] void should_only_report_the_rejected_edit() => ReportedPositions.ShouldEqual(["p:10"]);
    [Fact] async Task should_store_the_next_edit() => (await Total()).ShouldEqual(2);
}
