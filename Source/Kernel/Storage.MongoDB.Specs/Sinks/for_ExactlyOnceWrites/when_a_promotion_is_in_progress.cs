// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_promotion_is_in_progress(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    Exception? _error;
    int _lookups;
    BsonValue? _primary;

    async Task Because()
    {
        await Increment("issue-1", 5);
        await _otherDatabase.RenameCollectionAsync(Container, $"replay-{Container}-promoting");
        Interrupt(
            command =>
            {
                if (LooksUpDestination(command)) _lookups++;
                return false;
            },
            () => { });

        _error = await Catch.Exception(() => Apply(CounterId, 10));
        _primary = await UuidOf(Container);
    }

    [Fact] void should_report_that_the_primary_is_changing() => _error.ShouldBeOfExactType<ReadModelPrimaryIsChanging>();
    [Fact] void should_attempt_three_times() => _lookups.ShouldEqual(3);
    [Fact] void should_not_create_the_primary() => _primary.ShouldBeNull();
}
