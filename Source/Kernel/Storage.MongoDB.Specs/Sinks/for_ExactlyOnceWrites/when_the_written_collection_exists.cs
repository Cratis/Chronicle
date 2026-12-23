// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_the_written_collection_exists(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    readonly List<BsonValue> _filters = [];

    async Task Because()
    {
        await Increment("issue-1", 5);
        Interrupt(
            command =>
            {
                if (command.CommandName == "listCollections") _filters.Add(command.Command["filter"]["name"].DeepClone());
                return false;
            },
            () => { });

        await Increment("issue-1", 10);
    }

    [Fact] void should_look_it_up_once_by_its_exact_name() => _filters.ShouldContainOnly((BsonValue)Container);
}
