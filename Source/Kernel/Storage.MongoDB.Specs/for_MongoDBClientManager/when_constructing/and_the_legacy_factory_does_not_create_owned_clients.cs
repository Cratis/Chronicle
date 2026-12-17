// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.when_constructing;

public class and_the_legacy_factory_does_not_create_owned_clients : Specification
{
    Exception? _error;
    MongoDBClientManager? _manager;

    void Because() => _error = Catch.Exception(() => _manager = new MongoDBClientManager(Substitute.For<IMongoDBClientFactory>()));

    [Fact] void should_refuse_the_factory_at_construction() => _error.ShouldBeOfExactType<MongoDBClientFactoryDoesNotCreateOwnedClients>();
}
