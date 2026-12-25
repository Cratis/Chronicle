// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ClusterStorage.when_a_projection_stores_a_changeset;

public class and_changeset_storage_is_off : given.a_cluster_storage_with_the_setting
{
    Task Because() => StoreWithChangesetStorage(false);

    [Fact] void should_not_store_it() => _database.DidNotReceive().Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>());
    [Fact] void should_not_fail() => _error.ShouldBeNull();
}
