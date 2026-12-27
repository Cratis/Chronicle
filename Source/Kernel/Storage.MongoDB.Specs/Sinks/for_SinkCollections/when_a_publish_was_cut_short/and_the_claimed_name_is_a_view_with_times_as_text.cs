// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// A view has no UUID, so it can never be recognized as the claimed collection of a replay. Using the read model must
/// say so instead of looking again without end.
/// </summary>
/// <param name="fixture">The <see cref="ReplicaSetMongoDBFixture"/>.</param>
[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_claimed_name_is_a_view_with_times_as_text(ReplicaSetMongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    static readonly TimeSpan _longEnough = TimeSpan.FromSeconds(30);

    Exception? _error;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_refuse() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_not_create_the_live_collection() => _collections.ShouldNotContain(LiveName);

    protected override async Task Establish()
    {
        await Write("source", "other");
        await Database.CreateViewAsync<BsonDocument, BsonDocument>(PromotingName, "source", Array.Empty<BsonDocument>());
    }

    protected override async Task Because()
    {
        _error = await Catch.Exception(async () => await CollectionsOfAServer(requested: TimeOfDayFormat.Text).ResolveFormat().AsTask().WaitAsync(_longEnough));
        _collections = await CollectionNames();
    }
}
