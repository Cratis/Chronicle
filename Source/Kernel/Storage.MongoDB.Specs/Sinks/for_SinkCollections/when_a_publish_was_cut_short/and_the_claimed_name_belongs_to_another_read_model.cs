// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// A collection under the claimed name can be another read model's own live collection. It is not ours to rename.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_claimed_name_belongs_to_another_read_model(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _other;
    Exception? _error;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_leave_the_other_read_model_alone() => _other.ShouldEqual("other");

    protected override Task Establish() => Write(PromotingName, "other");

    protected override async Task Because()
    {
        var other = new ReadModelDefinition(
            "other",
            PromotingName,
            "Other",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            []);
        var registered = Substitute.For<IRegisteredReadModels>();
        registered.GetAll().Returns([other]);
        _error = await Catch.Exception(SinkOfAServer(registered).EnsureIndexes);
        _other = await VersionIn(PromotingName);
    }
}
