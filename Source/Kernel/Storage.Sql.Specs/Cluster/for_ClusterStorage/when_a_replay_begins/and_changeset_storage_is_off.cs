// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.when_a_replay_begins;

/// <summary>
/// Changesets stored before the setting was turned off, or by an earlier version that ignored it, are removed when the read
/// model is replayed.
/// </summary>
public class and_changeset_storage_is_off : given.a_changeset_storage_with_the_setting
{
    string[] _stored;

    protected override bool StoresChangesets => false;

    async Task Establish() => await StoreDirectly(Replayed, Replayed, Other);

    async Task Because()
    {
        _error = await Catch.Exception(() => _changesets.BeginReplay(Replayed));
        _stored = await ReadModelsWithStoredChangesets();
    }

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_remove_only_what_is_stored_for_the_replayed_read_model() => _stored.ShouldContainOnly(Other);
}
