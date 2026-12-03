// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_a_client_delivery_times_out : given.a_performing_job_step
{
    const string PartitionMarker = "partition-timeout-marker";
    const ObserverType RegisteredType = ObserverType.Reactor;
    readonly Meter _meter = new(nameof(and_a_client_delivery_times_out));
    readonly TaskCompletionSource _barrier = new();
    IReactorObserverSubscriber _client;
    Catch<JobStepResult> _result;
    bool _held;

    protected override void ConfigureBeforeActivation()
    {
        _performState.IsPrepared = true;
        _silo.AddService<ISubscriberCallTelemetry>(new SubscriberCallTelemetry(_meter));
        _observer.GetInformation().Returns(new ObserverInformationSnapshot(
            ObserverDefinition.Empty with { Type = RegisteredType }, new(), true, DateTimeOffset.UnixEpoch));
    }

    void Establish()
    {
        var silo = SiloAddress.FromParsableString("127.0.0.1:11111@1");
        var target = new ObserverSubscriberTarget(silo, new ConnectedClient { ConnectionId = "A" });
        var subscription = new ObserverSubscription(_performState.ObserverKey.ObserverId, _performState.ObserverKey, [], typeof(IReactorObserverSubscriber), silo) { Targets = [target] };
        _observer.GetSubscription().Returns(subscription);
        _client = Substitute.For<IReactorObserverSubscriber>();
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(Task.FromException<ObserverSubscriberResult>(new TimeoutException()));
        _client.Drain().Returns(_barrier.Task);
        _silo.AddProbe(_ => _client);
        _eventCursor.Current.Returns([CreateEvent(1UL, PartitionMarker)]);
    }

    async Task Because()
    {
        var request = new HandleEventsForObserverArguments(
            _performState.ObserverKey,
            RegisteredType,
            _performState.StartEventSequenceNumber,
            _performState.EndEventSequenceNumber,
            _performState.EventObservationState,
            []);
        (await _jobStep.Prepare(request)).IsSuccess.ShouldBeTrue();
        var perform = _jobStep.InvokePerformStep(_performState);
        _held = !perform.IsCompleted;
        _barrier.SetResult();
        _result = await perform;
    }

    void Destroy() => _meter.Dispose();

    [Fact] void should_hold_the_step_until_the_original_client_drains() => _held.ShouldBeTrue();
    [Fact] void should_not_immediately_retry_the_abandoned_delivery() => _ = _client.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact]
    void should_retain_the_original_identity_when_reporting_the_transient_timeout()
    {
        _result.TryGetResult(out var result).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(result, new JsonSerializerOptions(), out var failure).ShouldBeTrue();
        failure.DeliveryFence!.Targets!.Single().ConnectionId.ShouldEqual("A");
    }

    [Fact]
    void should_record_observer_identity_separately_after_preparing_the_activated_step()
    {
        _result.TryGetResult(out var result).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(result, new JsonSerializerOptions(), out var failure).ShouldBeTrue();
        var messages = failure.Messages.ToArray();
        messages.Length.ShouldEqual(2);
        failure.Partition.ShouldEqual((Key)PartitionMarker);
        var key = _performState.ObserverKey;
        foreach (var identifier in new[] { key.ObserverId.Value, RegisteredType.ToString(), key.EventStore.Value, key.Namespace.Value }) messages[1].ShouldContain(identifier);
        Assert.DoesNotContain(PartitionMarker, messages[1]);
    }

    [Fact] async Task should_not_read_the_observer_type_again_after_preparation() => await _observer.Received(1).GetInformation();
}
