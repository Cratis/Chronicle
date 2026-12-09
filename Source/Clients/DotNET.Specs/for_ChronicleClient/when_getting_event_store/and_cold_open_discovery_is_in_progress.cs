// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;

namespace Cratis.Chronicle.for_ChronicleClient.when_getting_event_store;

public class and_cold_open_discovery_is_in_progress : Specification
{
    readonly Lock _callingFirstOpen = new();
    readonly TaskCompletionSource _discoveryStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseDiscovery = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ChronicleClient _client;
    bool _secondOpenWasPending;
    IEventStore[] _stores;

    void Establish()
    {
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        connection.Lifecycle.Returns(Substitute.For<IConnectionLifecycle>());
        ((IChronicleServicesAccessor)connection).Services.Returns(Substitute.For<IServices>());
        var artifacts = Substitute.For<IClientArtifactsProvider>();
        artifacts.EventTypes.Returns(_ =>
        {
            // Fail rather than deadlock if discovery is performed inline with the first call.
            _callingFirstOpen.IsHeldByCurrentThread.ShouldBeFalse();
            _discoveryStarted.TrySetResult();
            _releaseDiscovery.Task.GetAwaiter().GetResult();
            return Array.Empty<Type>();
        });
        _client = new ChronicleClient(connection, new ChronicleOptions { AutoDiscoverAndRegister = true }, artifacts);
    }

    async Task Because()
    {
        Task<IEventStore> first;
        lock (_callingFirstOpen)
        {
            first = _client.GetEventStore("the-store", "the-namespace");
        }

        Task<IEventStore> second;
        try
        {
            await Task.WhenAny(_discoveryStarted.Task, first).Unwrap();
            second = _client.GetEventStore("the-store", "the-namespace");
            _secondOpenWasPending = !second.IsCompleted;
        }
        finally
        {
            _releaseDiscovery.TrySetResult();
        }

        _stores = await Task.WhenAll(first, second);
    }

    void Destroy() => _client.Dispose();

    [Fact] void should_return_a_pending_task_to_the_second_caller() => _secondOpenWasPending.ShouldBeTrue();
    [Fact] void should_hand_both_callers_the_same_instance() => Assert.Same(_stores[0], _stores[1]);
}
