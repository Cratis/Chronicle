// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_the_drain_fails_for_the_same_partition(MongoDBFixture fixture) : given.a_failing_write_queued_for_the_same_partition(fixture)
{
    SinkWriteResult _immediate;

    async Task Because() => _immediate = await WriteLaterEventImmediately();

    [Fact] void should_report_the_failed_event() => _immediate.FailedPartitions.Single().EventSequenceNumber.Value.ShouldEqual(10UL);
    [Fact] async Task should_not_write_the_later_change() => (await Document(_queuedKey))!.Contains("info").ShouldBeFalse();
}
