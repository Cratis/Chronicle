// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Bindings.for_MaterializationBindingCollections;

/// <summary>
/// MongoDB Atlas Flex and shared tiers only accept a plain string or a regular expression as the name filter (#7364).
/// </summary>
public class when_looking_for_the_initialized_catalog : Specification
{
    static readonly string[] _catalog =
    [
        WellKnownCollectionNames.MaterializationBindings,
        WellKnownCollectionNames.MaterializationPublicationReceipts,
        WellKnownCollectionNames.FenceGates
    ];

    IMongoDatabase _database;
    ListCollectionNamesOptions _options;
    BsonValue _name;

    async Task Establish()
    {
        _database = Substitute.For<IMongoDatabase>();
        _database.Client.Returns(Substitute.For<IMongoClient>());
        _database.DatabaseNamespace.Returns(new DatabaseNamespace("bindings"));
        _database.ListCollectionNamesAsync(Arg.Any<ListCollectionNamesOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _options = call.Arg<ListCollectionNamesOptions>();
                _name = _options.Filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry))["name"];
                var cursor = Substitute.For<IAsyncCursor<string>>();
                cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
                cursor.Current.Returns(_catalog);
                return Task.FromResult(cursor);
            });
        await MaterializationBindingCollections.Ensure(_database);
    }

    Task Because() => MaterializationBindingCollections.Ensure(_database);

    [Fact] void should_look_with_a_regular_expression() => _name.IsBsonRegularExpression.ShouldBeTrue();
    [Fact] void should_match_every_collection_of_the_catalog() => BranchCollectionNames.Matching([.. _catalog, "other", $"{_catalog[0]}-other"], _options.Filter).ShouldContainOnly(_catalog);
    [Fact] void should_only_ask_for_authorized_collections() => _options.AuthorizedCollections.ShouldEqual(true);
}
