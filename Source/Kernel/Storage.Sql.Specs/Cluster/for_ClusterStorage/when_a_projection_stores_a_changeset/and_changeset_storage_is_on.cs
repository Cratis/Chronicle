// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.when_a_projection_stores_a_changeset;

public class and_changeset_storage_is_on : given.a_cluster_storage_with_the_setting
{
    Task Because() => StoreWithChangesetStorage(true);

    [Fact] void should_store_it_in_the_namespace_database() => _error.ShouldBeOfExactType<DatabaseWasUsed>();
}
