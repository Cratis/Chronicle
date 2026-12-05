// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollectionGuards;

public class when_replay_names_belong_to_another_read_model : Specification
{
    [Theory]
    [InlineData("replay-things", "replay-things")]
    [InlineData("replay-things-promoting", "replay-things-promoting")]
    [InlineData("things-promoting", "replay-things-promoting")]
    public void should_refuse_overlap_with_a_registered_read_model(string other, string collection)
    {
        var error = Catch.Exception(() => Check("things", other));

        error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
        ((SinkCollectionOperationRefused)error!).Collection.ShouldEqual(collection);
    }

    [Theory]
    [InlineData("things", "things")]
    [InlineData("replay-things", "things")]
    public void should_allow_a_shared_container_or_replaying_the_victim(string primary, string other) =>
        Catch.Exception(() => Check(primary, other)).ShouldBeNull();

    static void Check(string primary, string other) => SinkCollectionGuards.ThrowIfReplayNamesBelongToAnotherReadModel(SinkCollectionNames.For(primary), "model", [
        new ReadModelDefinition(
            "other",
            other,
            "Other",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.NotSet,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            [])]);
}
