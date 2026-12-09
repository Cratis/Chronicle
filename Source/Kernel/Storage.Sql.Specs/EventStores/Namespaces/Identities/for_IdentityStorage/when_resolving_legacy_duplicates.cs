// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities.for_IdentityStorage.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities.for_IdentityStorage;

public class when_resolving_legacy_duplicates : a_sqlite_identity_store
{
    readonly IdentityId _lowerId = Guid.Parse("00000001-0000-0000-0000-000000000000");
    readonly IdentityId _higherId = Guid.Parse("00000100-0000-0000-0000-000000000000");
    readonly Concepts.Identities.Identity _lowerIdentity = new("person", "First name", "username");
    readonly Concepts.Identities.Identity _higherIdentity = new("person", "Second name", "UserName");
    Concepts.Identities.Identity _resolvedLower;
    Concepts.Identities.Identity _resolvedHigher;
    IdentityId _resolvedByUserName;
    IdentityId _resolvedBySubject;
    int _rowCount;

    async Task Establish()
    {
        await using var context = CreateContext();
        context.Identities.AddRange(_higherIdentity.ToEntity(_higherId), _lowerIdentity.ToEntity(_lowerId));
        await context.SaveChangesAsync();
    }

    async Task Because()
    {
        await Storage.Populate();
        _resolvedLower = await Storage.GetSingleFor(_lowerId);
        _resolvedHigher = await Storage.GetSingleFor(_higherId);
        _resolvedByUserName = await Storage.GetSingleFor(new Concepts.Identities.Identity(string.Empty, "First name", "USERNAME"));
        _resolvedBySubject = await Storage.GetSingleFor(new Concepts.Identities.Identity("person", "First name"));

        await using var context = CreateContext();
        _rowCount = await context.Identities.CountAsync();
    }

    [Fact] void should_resolve_the_lower_id_to_its_own_identity() => _resolvedLower.ShouldEqual(_lowerIdentity);
    [Fact] void should_resolve_the_higher_id_to_its_own_identity() => _resolvedHigher.ShouldEqual(_higherIdentity);
    [Fact] void should_resolve_the_normalized_username_to_the_lowest_id() => _resolvedByUserName.ShouldEqual(_lowerId);
    [Fact] void should_resolve_the_subject_to_the_lowest_id() => _resolvedBySubject.ShouldEqual(_lowerId);
    [Fact] void should_not_insert_another_identity() => _rowCount.ShouldEqual(2);
}
