// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.given;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.InMemory;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Services.Observation.for_FailedPartitionSummaries;

public class when_reading_a_partition_in_another_namespace
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_only_find_the_partition_in_its_own_namespace(bool grpc)
    {
        using var stores = new EventStoreStorages(new KnownInstancesOf<ISinkFactory>([]), Substitute.For<Cratis.Choreography.Storage.IJobsStorage>());
        var storage = new Storage.InMemory.Storage(stores, Substitute.For<ISystemStorage>());
        var store = storage.GetEventStore("store");
        await store.Namespaces.Ensure("source");
        await store.Namespaces.Ensure("other");
        var partition = new Concepts.Observation.FailedPartition { ObserverId = "observer" };
        await store.GetNamespace("source").FailedPartitions.Save(partition.ObserverId, new() { Partitions = [partition] });
        using var caller = new an_entitled_caller(access: StoreAccess.Read);

        (await FoundIn("source")).ShouldBeTrue();
        (await FoundIn("other")).ShouldBeFalse();

        async Task<bool> FoundIn(string @namespace)
        {
            if (grpc)
            {
                var result = await given.FailedPartitionDetailCalls.Grpc(storage, "store", @namespace, partition.Id.Value, caller.Context);
                result.IsSuccess.ShouldBeTrue();
                return result.Data.Found;
            }

            var arc = await given.FailedPartitionDetailCalls.Arc(storage, "store", @namespace, partition.Id.Value, caller.Http.RequestServices);
            arc.IsSuccess.ShouldBeTrue();
            return Assert.IsType<FailedPartitionDetail>(arc.Data).Found;
        }
    }
}
