// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_exactly_once;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_event_was_applied_before_an_abandoned_replay(ReplicaSetMongoDBFixture fixture) : Contract.and_the_event_was_applied_before_an_abandoned_replay<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { ConnectionString = fixture.ConnectionString };
}
