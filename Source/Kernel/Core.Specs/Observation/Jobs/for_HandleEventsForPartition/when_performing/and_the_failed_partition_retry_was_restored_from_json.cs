// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Setup.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_failed_partition_retry_was_restored_from_json : given.an_ordinary_failed_partition_retry
{
    async Task Establish()
    {
        var id = new Guid("c087c2d9-aea5-413b-bdda-0c37e2026577");
        await PrepareProjectionRetry(new Key(id, ArrayIndexers.NoIndexers));
        var services = new ServiceCollection();
        SerializationConfigurationExtensions.ConfigureKernelSerialization(services);
        await using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<JsonSerializerOptions>();
        var json = JsonSerializer.Serialize(_stateStorage.State, options);
        _stateStorage.State = JsonSerializer.Deserialize<HandleEventsForPartitionState>(json, options)!;
        _projectionDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(_failedAt));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    [Fact] async Task should_send_the_stored_position_for_the_guid_event_source() =>
        await _projectionDelivery.Received(1).OnNext(
            Arg.Is<Key>(key => key.ToString() == _partition.ToString()),
            Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == _failedAt),
            Arg.Is<ObserverSubscriberContext>(context => context.RetriesFailedPartition == true && context.RetryPosition == _storedPosition));
}
