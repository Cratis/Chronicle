// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.given;

public class a_client_manager : Specification
{
    protected IMongoDBOwnedClientFactory _ownedFactory;
    protected MongoDBClientManager _manager;

    void Establish()
    {
        var permanentFactory = Substitute.For<IMongoDBClientFactory>();
        permanentFactory.Create(Arg.Any<MongoClientSettings>()).Returns(_ => Substitute.For<IMongoClient>());
        _ownedFactory = Substitute.For<IMongoDBOwnedClientFactory>();
        _ownedFactory.CreateOwned(Arg.Any<MongoClientSettings>()).Returns(_ => Substitute.For<IMongoClient>());
        _manager = new(permanentFactory, _ownedFactory);
    }

    protected static MongoClientSettings CreateSettings() => new()
    {
        Server = new MongoServerAddress("shared"),
        Credential = MongoCredential.CreateCredential("admin", "tenant", "example")
    };
}
