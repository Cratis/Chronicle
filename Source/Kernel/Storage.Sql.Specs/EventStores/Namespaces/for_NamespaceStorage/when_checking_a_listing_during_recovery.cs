// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sql.for_Database.given;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.for_NamespaceStorage;

public class when_checking_a_listing_during_recovery : a_sqlite_database
{
    const string Store = "lifecycle-store";
    NamespaceStorage _names;
    bool _listedBeforeDeletion;
    bool _listedUnderDifferentCase;
    bool _listedAfterDeletion;

    async Task Establish()
    {
        var lifecycles = new NamespaceLifecycleStorage(() => _database.EventStore(Store));
        _names = new(Store, _database, lifecycles);
        var now = DateTimeOffset.UtcNow;
        await _names.Create("Tenant", now);
        var lifecycle = NamespaceLifecycle.Open("Tenant", NamespaceIncarnationId.New(), now) with { Status = NamespaceLifecycleStatus.RecoveryRequired };
        (await lifecycles.TryWrite("Tenant", null, lifecycle)).ShouldBeTrue();
    }

    async Task Because()
    {
        _listedBeforeDeletion = await _names.IsListed("Tenant");
        _listedUnderDifferentCase = await _names.IsListed("tenant");
        await _names.Delete("Tenant");
        _listedAfterDeletion = await _names.IsListed("Tenant");
    }

    [Fact] void should_find_the_listing_while_admission_is_closed() => _listedBeforeDeletion.ShouldBeTrue();
    [Fact] void should_not_match_a_differently_cased_name() => _listedUnderDifferentCase.ShouldBeFalse();
    [Fact] void should_not_find_the_listing_after_deletion() => _listedAfterDeletion.ShouldBeFalse();
}
