// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_exactly_once;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_failed_partition_is_retried_after_later_events(ReplicaSetMongoDBFixture fixture) : Contract.and_a_failed_partition_is_retried_after_later_events<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { ConnectionString = fixture.ConnectionString };
}
