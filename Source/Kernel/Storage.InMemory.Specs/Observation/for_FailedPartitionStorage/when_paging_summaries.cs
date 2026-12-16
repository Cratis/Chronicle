// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_FailedPartitionStorage;

public class when_paging_summaries : when_paging_failed_partition_summaries, IDisposable
{
    readonly FailedPartitionStorage _storage = new();

    protected override IFailedPartitionsStorage Storage => _storage;

    public void Dispose()
    {
        _storage.Dispose();
        GC.SuppressFinalize(this);
    }
}
