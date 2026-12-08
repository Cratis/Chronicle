// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities.for_IdentityStorage.given;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities.for_IdentityStorage;

public class when_getting_by_ids : a_sqlite_identity_store
{
    IdentityId _id;
    IReadOnlyDictionary<IdentityId, Concepts.Identities.Identity> _result;

    async Task Establish()
    {
        _id = await Storage.GetSingleFor(new Concepts.Identities.Identity("person", "Old name", "username"));
        await Storage.Populate();
        var writer = new IdentityStorage("store", "tenant", Database);
        await writer.Rename("person", "Current name");
    }

    async Task Because() => _result = await Storage.GetByIds([_id, IdentityId.New(), _id]);

    [Fact] void should_omit_missing_ids() => _result.Keys.ShouldContainOnly(_id);
    [Fact] void should_bypass_the_stale_reader_cache() => _result[_id].Name.ShouldEqual("Current name");
}
