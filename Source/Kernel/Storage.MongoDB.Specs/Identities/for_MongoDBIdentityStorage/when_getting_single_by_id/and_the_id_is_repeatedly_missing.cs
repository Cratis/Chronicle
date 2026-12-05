// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Identities.for_MongoDBIdentityStorage.when_getting_single_by_id;

public class and_the_id_is_repeatedly_missing : given.an_identity_cache
{
    readonly IdentityId _id = IdentityId.New();
    readonly Identity _identity = new("subject", "Name", "username");
    Identity[] _misses;
    Identity _foundAfterRefresh;

    async Task Because()
    {
        _misses = [await _store.GetSingleFor(_id), await _store.GetSingleFor(_id), await _store.GetSingleFor(_id)];

        _identitiesFromDatabase.Add(new MongoDBIdentity { Id = _id, Subject = _identity.Subject, Name = _identity.Name, UserName = _identity.UserName });
        _time.Seconds += 10;
        _foundAfterRefresh = await _store.GetSingleFor(_id);
    }

    [Fact] void should_report_the_absent_identity_as_unknown() => _misses.All(_ => _ == Identity.Unknown).ShouldBeTrue();

    [Fact] void should_discover_an_external_registration_after_the_interval() => _foundAfterRefresh.ShouldEqual(_identity);

    [Fact] async Task should_only_read_once_per_interval() =>
        await _collection.Received(2).FindAsync<MongoDBIdentity>(Arg.Any<FilterDefinition<MongoDBIdentity>>(), null, default);
}
