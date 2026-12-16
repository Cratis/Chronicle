// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_FederationPendingKeyStorage;

public class when_a_pending_key_write_is_rejected : Specification
{
    const string WrappedKey = "wrapped-key-marker";
    readonly FederationPendingKeyState _pending = new("renewal", DateTimeOffset.UnixEpoch, "attempt", WrappedKey, "installed");
    FederationPendingKeyStorage _storage;
    Exception _error;

    void Establish()
    {
        var database = Substitute.For<IDatabase>();
        var collection = Substitute.For<IMongoCollection<FederationPendingKeyDocument>>();
        database.GetCollection<FederationPendingKeyDocument>(WellKnownCollectionNames.FederationPendingKeys).Returns(collection);
        collection.ReplaceOneAsync(Arg.Any<FilterDefinition<FederationPendingKeyDocument>>(), Arg.Any<FederationPendingKeyDocument>(), Arg.Any<ReplaceOptions>())
            .Returns(call => Task.FromException<ReplaceOneResult>(new MongoException(call.Arg<FederationPendingKeyDocument>().State.ProtectedPrivateKey)));
        _storage = new(database);
    }

    async Task Because() => _error = await Catch.Exception(() => _storage.Save(_pending));

    [Fact] void should_not_report_the_key_in_the_message() => _error.Message.ShouldNotContain(WrappedKey);
    [Fact] void should_not_include_the_original_error_in_the_details() => _error.ToString().ShouldNotContain(WrappedKey);
}
