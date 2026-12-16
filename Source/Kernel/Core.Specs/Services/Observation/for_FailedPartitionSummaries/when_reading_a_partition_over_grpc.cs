// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf;

namespace Cratis.Chronicle.Services.Observation.for_FailedPartitionSummaries;

public class when_reading_a_partition_over_grpc
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_round_trip_whether_the_requested_partition_exists(bool exists)
    {
        FailedPartitionId id = Guid.NewGuid();
        var storage = Substitute.For<IStorage>();
        var partitions = Substitute.For<IFailedPartitionsStorage>();
        storage.GetEventStore("store").GetNamespace("namespace").FailedPartitions.Returns(partitions);
        partitions.GetById(id).Returns(exists ? new FailedPartition { Id = id, ObserverId = "observer" } : null);
        var service = new FailedPartitionSummaries(storage, NamespaceCasingContext.Create(), NullLogger<FailedPartitionSummaries>.Instance);

        var response = Serializer.DeepClone(await service.GetFailedPartitionDetail(
            new() { EventStore = "store", Namespace = "namespace", Id = id.Value },
            AuthenticatedCalls.As("reader")));

        response.IsSuccess.ShouldBeTrue();
        response.Data.Found.ShouldEqual(exists);
        if (exists) response.Data.Id.ShouldEqual(id.Value);
    }
}
