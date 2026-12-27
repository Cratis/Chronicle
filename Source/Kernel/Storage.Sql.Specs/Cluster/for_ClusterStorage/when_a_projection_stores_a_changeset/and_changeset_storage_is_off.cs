// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.when_a_projection_stores_a_changeset;

public class and_changeset_storage_is_off : given.a_changeset_storage_with_the_setting
{
    string[] _stored;

    protected override bool StoresChangesets => false;

    async Task Because()
    {
        _error = await Catch.Exception(() => Save(Replayed));
        _stored = await ReadModelsWithStoredChangesets();
    }

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_not_store_it() => _stored.ShouldBeEmpty();
}
