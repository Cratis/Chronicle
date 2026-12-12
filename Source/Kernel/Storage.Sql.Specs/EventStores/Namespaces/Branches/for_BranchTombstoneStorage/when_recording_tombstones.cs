// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches.for_BranchTombstoneStorage;

public class when_recording_tombstones : Namespaces.given.a_migrated_namespace_database
{
    static readonly BranchSuffix _staging = BranchSuffix.For(new RehearsalName("Staging"));
    static readonly BranchSuffix _branch = BranchSuffix.For(new BranchId("run-1"));
    BranchTombstoneStorage _storage;
    bool _removedInStaging;
    bool _removedInTheBranch;
    bool _restored;
    IReadOnlySet<string> _all;
    IReadOnlySet<string> _afterClearing;

    async Task Establish()
    {
        _storage = new(_eventStore, _namespace, _database);
        await _storage.Add(_staging, "orders", "a");
        await _storage.Add(_staging, "orders", "a");
        await _storage.Add(_staging, "orders", new string('k', 2000));
        await _storage.Add(_staging, "orders", "b");
        await _storage.Add(_staging, "customers", "c");
    }

    async Task Because()
    {
        _removedInStaging = await _storage.Contains(_staging, "orders", "a");
        _removedInTheBranch = await _storage.Contains(_branch, "orders", "a");
        await _storage.Remove(_staging, "orders", "b");
        _restored = !await _storage.Contains(_staging, "orders", "b");
        _all = await _storage.GetAll(_staging, "orders");
        await _storage.Clear(_staging, "orders");
        _afterClearing = await _storage.GetAll(_staging, "orders");
    }

    [Fact] void should_know_an_instance_was_removed() => _removedInStaging.ShouldBeTrue();
    [Fact] void should_keep_tombstones_of_rehearsals_and_branches_apart() => _removedInTheBranch.ShouldBeFalse();
    [Fact] void should_forget_a_restored_instance() => _restored.ShouldBeTrue();
    [Fact] void should_hold_each_key_once_however_long_it_is() => _all.ShouldContainOnly("a", new string('k', 2000));
    [Fact] void should_clear_only_the_container() => _afterClearing.ShouldBeEmpty();
}
