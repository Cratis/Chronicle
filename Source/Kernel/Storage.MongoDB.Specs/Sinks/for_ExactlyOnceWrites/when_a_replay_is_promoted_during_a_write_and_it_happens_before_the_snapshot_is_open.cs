// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_replay_is_promoted_during_a_write_and_it_happens_before_the_snapshot_is_open(ReplicaSetMongoDBFixture fixture) : given.a_promotion_during_a_write(fixture)
{
    protected override bool IsTheMoment(CommandStartedEvent command) => IsCommand(command, "find", SinkProvenanceNames.AppliedLedger);

    Task Because() => WriteWhileAReplayIsPromoted();

    [Fact] void should_write_the_promoted_collection() => _written.ShouldEqual(2);
    [Fact] void should_leave_the_collection_moved_aside_alone() => _movedAside.ShouldEqual(1);
    [Fact] void should_record_the_position_for_the_collection_holding_the_document() => _positionCollection.ShouldEqual(_primary);
}
