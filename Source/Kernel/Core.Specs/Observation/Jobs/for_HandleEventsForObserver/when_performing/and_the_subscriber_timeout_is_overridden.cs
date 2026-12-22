// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

[PerFactSpecificationLifecycle]
public class and_the_subscriber_timeout_is_overridden : given.a_performing_job_step
{
    readonly given.AdjustableTimeProvider _clock = new();
    IReactorObserverSubscriber _subscriber;

    protected override TimeProvider CreateTimeProvider() => _clock;

    protected override void ConfigureBeforeActivation()
    {
        _performState.IsPrepared = true;
        _observer.GetInformation().Returns(new ObserverInformationSnapshot(
            ObserverDefinition.Empty with { Type = ObserverType.Reactor }, new(), true, _clock.GetUtcNow()));
    }

    void Establish()
    {
        var key = _performState.ObserverKey;
        _observer.GetSubscription().Returns(new ObserverSubscription(key.ObserverId, key, [], typeof(IReactorObserverSubscriber), SiloAddress.Zero));
        _subscriber = Substitute.For<IReactorObserverSubscriber>();
        _silo.AddProbe(_ => _subscriber);
        _eventCursor.Current.Returns([CreateEvent(1UL, "partition")]);
    }

    [Theory]
    [InlineData(60, 90, 180)]
    [InlineData(0, null, null)]
    public async Task should_send_background_deadlines_only_when_the_hold_is_enabled(int hold, int? deliverAfter, int? abandonAfter)
    {
        ConfigureTimeout(90, hold);
        ObserverSubscriberContext? context = null;
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(call =>
        {
            context = call.Arg<ObserverSubscriberContext>();
            return ObserverSubscriberResult.Ok(1UL);
        });
        var now = _clock.GetUtcNow();

        await Perform();

        context.ShouldNotBeNull();
        context!.DeliverBy.ShouldEqual(deliverAfter is { } delivery ? now.AddSeconds(delivery) : null);
        context.AbandonAt.ShouldEqual(abandonAfter is { } abandonment ? now.AddSeconds(abandonment) : null);
    }

    [Fact]
    async Task should_time_out_an_unanswered_call_at_the_shorter_override()
    {
        ConfigureTimeout(1, 0);
        var answer = new TaskCompletionSource<ObserverSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(answer.Task);
        try
        {
            var outcome = await Perform().WaitAsync(TimeSpan.FromSeconds(10), _clock);

            outcome.TryGetResult(out var result).ShouldBeTrue();
            TransientTimeouts.TryGetTransientFailure(result, new JsonSerializerOptions(), out _).ShouldBeTrue();
            answer.Task.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            answer.TrySetResult(ObserverSubscriberResult.Ok(1UL));
        }
    }

    void ConfigureTimeout(int seconds, int hold)
    {
        var monitor = Substitute.For<IOptionsMonitor<ChronicleOptions>>();
        monitor.CurrentValue.Returns(new ChronicleOptions
        {
            Observers = new Observers { SubscriberTimeout = 30, AbandonedDeliveryHold = hold },
            ObserverSubscriberTimeouts = { [_performState.ObserverKey] = seconds }
        });
        var provider = new ConfigurationForObserverProvider(monitor);
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(call => provider.GetFor(call.Arg<string>()));
    }

    async Task<Catch<JobStepResult>> Perform()
    {
        var request = new HandleEventsForObserverArguments(
            _performState.ObserverKey,
            ObserverType.Reactor,
            _performState.StartEventSequenceNumber,
            _performState.EndEventSequenceNumber,
            _performState.EventObservationState,
            []);
        (await _jobStep.Prepare(request)).IsSuccess.ShouldBeTrue();
        return await _jobStep.InvokePerformStep(_performState);
    }
}
