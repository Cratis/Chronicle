// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_beginning_a_replay;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Fencing.for_Sink.contract.when_beginning_a_replay;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_an_interrupted_replay_had_applied_the_event(ReplicaSetMongoDBFixture fixture) : Contract.and_an_interrupted_replay_had_applied_the_event<FencedMongoSinkHarness>
{
    protected override FencedMongoSinkHarness CreateHarness() => new() { ConnectionString = fixture.ConnectionString };
}
