// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_many_partitions_update_the_rejected_document(MongoDBFixture fixture) : given.a_buffered_note_edit_for_a_shared_counter(fixture)
{
    async Task Establish()
    {
        await Handle(EditAt("q", 13UL));
        await Handle(EditAt("r", 14UL));
        await Handle(EditAt("s", 15UL));
        await Handle(EditAt("t", 16UL));
        await Handle(EditAt("q", 17UL));
        await Handle(EditAt("r", 18UL));
        await Handle(EditAt("s", 19UL));
        await Handle(EditAt("t", 20UL));
    }

    Task Because() => CloseAndRetry();

    [Fact] void should_report_each_partition_once_at_its_earliest_failed_edit() =>
        ReportedPositions.ShouldEqual(["p:10", "q:13", "r:14", "s:15", "t:16"]);
}
