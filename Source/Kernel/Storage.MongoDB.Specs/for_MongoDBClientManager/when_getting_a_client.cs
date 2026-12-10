// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_getting_a_client : Specification
{
    MongoDBClientManager _manager;

    void Establish()
    {
        var factory = Substitute.For<IMongoDBClientFactory, IMongoDBOwnedClientFactory>();
        ((IMongoDBOwnedClientFactory)factory).CreateOwned(Arg.Any<MongoClientSettings>()).Returns(call => new MongoClient(call.Arg<MongoClientSettings>()));
        _manager = new MongoDBClientManager(factory);
    }

    [Theory]
    [InlineData(null, "Cratis.Chronicle.Storage")]
    [InlineData("my-storage", "my-storage")]
    void should_name_the_client(string? configuredName, string expectedName)
    {
        var url = new MongoUrlBuilder { Server = new MongoServerAddress("localhost"), ApplicationName = configuredName }.ToMongoUrl();
        using var client = _manager.GetClientFor(MongoClientSettings.FromUrl(url));

        client.Settings.ApplicationName.ShouldEqual(expectedName);
    }
}
