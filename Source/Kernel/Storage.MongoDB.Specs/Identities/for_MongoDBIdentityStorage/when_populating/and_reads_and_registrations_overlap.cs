// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Identities.for_MongoDBIdentityStorage.when_populating;

public class and_reads_and_registrations_overlap : given.an_identity_cache
{
    readonly TaskCompletionSource<IAsyncCursor<MongoDBIdentity>> _load = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly IdentityId _existingId = IdentityId.New();
    readonly Identity _existing = new("existing", "Existing", "existing");
    readonly Identity _first = new("first", "First", "first");
    readonly Identity _second = new("second", "Second", "second");
    Identity _readIdentity;
    IdentityId[] _registeredIds;
    Identity _firstRegistered;
    Identity _secondRegistered;

    void Establish()
    {
        _collection.FindAsync<MongoDBIdentity>(Arg.Any<FilterDefinition<MongoDBIdentity>>(), null, default).Returns(_ => _load.Task);
    }

    async Task Because()
    {
        var read = _store.GetSingleFor(_existingId);
        var first = _store.GetSingleFor(_first);
        var second = _store.GetSingleFor(_second);
        var duplicate = _store.GetSingleFor(_first);

        var cursor = Substitute.For<IAsyncCursor<MongoDBIdentity>>();
        cursor.MoveNextAsync(default).Returns(true, false);
        cursor.Current.Returns([new MongoDBIdentity { Id = _existingId, Subject = _existing.Subject, Name = _existing.Name, UserName = _existing.UserName }]);
        _load.SetResult(cursor);

        _readIdentity = await read;
        _registeredIds = await Task.WhenAll(first, second, duplicate);
        _firstRegistered = await _store.GetSingleFor(_registeredIds[0]);
        _secondRegistered = await _store.GetSingleFor(_registeredIds[1]);
    }

    [Fact] async Task should_load_the_collection_once() =>
        await _collection.Received(1).FindAsync<MongoDBIdentity>(Arg.Any<FilterDefinition<MongoDBIdentity>>(), null, default);

    [Fact] void should_return_the_existing_identity() => _readIdentity.ShouldEqual(_existing);

    [Fact] void should_reuse_the_same_registration() => _registeredIds[2].ShouldEqual(_registeredIds[0]);

    [Fact]
    void should_keep_both_registrations_visible()
    {
        _firstRegistered.ShouldEqual(_first);
        _secondRegistered.ShouldEqual(_second);
    }
}
