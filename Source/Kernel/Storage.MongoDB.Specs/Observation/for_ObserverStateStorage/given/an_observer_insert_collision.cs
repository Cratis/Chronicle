// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.for_ColdStartStorage.given;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Driver;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.given;

public class an_observer_insert_collision : Specification
{
    protected ObserverStateStorage _storage;
    protected IMongoCollection<ObserverState> _collection;
    protected ObserverStateSaveResult _result;

    void Establish()
    {
        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        _collection = Substitute.For<IMongoCollection<ObserverState>>();
        database.GetObserverStateCollection().Returns(_collection);
        _collection.InsertOneAsync(Arg.Any<ObserverState>(), Arg.Any<InsertOneOptions>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(duplicate_keys.Duplicate());
        _collection.WithReadPreference(ReadPreference.Primary).Returns(_collection);
        _storage = new(database);
    }
}
