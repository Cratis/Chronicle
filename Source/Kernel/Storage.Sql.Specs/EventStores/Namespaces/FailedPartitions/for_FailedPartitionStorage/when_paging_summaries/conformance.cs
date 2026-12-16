// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.when_paging_summaries;

public abstract class conformance : when_paging_failed_partition_summaries
{
    protected override IFailedPartitionsStorage Storage { get; } = null!;

    protected conformance()
    {
        var eventStore = EventStoreName.System;
        var @namespace = EventStoreNamespaceName.Default;
        var database = Substitute.For<IDatabase>();
        database.Namespace(eventStore, @namespace).Returns(_ => new DbContextScope<NamespaceDbContext>(CreateContext(), static () => { }));
        Storage = new FailedPartitionStorage(eventStore, @namespace, database);
    }

    protected abstract NamespaceDbContext CreateContext();
}
