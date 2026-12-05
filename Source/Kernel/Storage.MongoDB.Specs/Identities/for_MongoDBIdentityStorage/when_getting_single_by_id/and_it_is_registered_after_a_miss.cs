// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Storage.MongoDB.Identities.for_MongoDBIdentityStorage.when_getting_single_by_id;

public class and_it_is_registered_after_a_miss : given.an_identity_cache
{
    readonly TaskCompletionSource<IdentityId> _pendingInsert = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _commit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly Identity _identity = new("subject", "Name", "username");
    Identity _beforeInsert;
    Identity _afterInsert;

    void Establish()
    {
        _collection.InsertOneAsync(Arg.Any<MongoDBIdentity>(), null, default).Returns(call =>
        {
            _pendingInsert.SetResult(call.Arg<MongoDBIdentity>().Id);
            return _commit.Task;
        });
    }

    async Task Because()
    {
        var registration = _store.GetSingleFor(_identity);
        var id = await _pendingInsert.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        try
        {
            _beforeInsert = await _store.GetSingleFor(id).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        }
        finally
        {
            _commit.SetResult();
        }

        await registration;
        _afterInsert = await _store.GetSingleFor(id);
    }

    [Fact] void should_not_publish_an_uncommitted_identity() => _beforeInsert.ShouldEqual(Identity.Unknown);

    [Fact] void should_find_the_identity_immediately_after_registration() => _afterInsert.ShouldEqual(_identity);
}
