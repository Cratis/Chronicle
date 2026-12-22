// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.for_CatchUpAdmission.given;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Microsoft.Extensions.Options;
using Orleans.Configuration;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

[PerFactSpecificationLifecycle]
public class and_the_subscriber_timeout_is_overridden : given.an_observer_with_a_page_subscriber
{
    readonly List<ObserverSubscriberContext> _pages = [];
    readonly List<ObserverSubscriberContext> _partitions = [];

    public and_the_subscriber_timeout_is_overridden() => _timeProvider = new ManualTimeProvider();

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, SubscriberTimeout = 10, AbandonedDeliveryHold = 60 };

    protected override void ConfigureProbes(TestKitSilo silo) => silo.AddService(Options.Create(new SiloMessagingOptions
    {
        ResponseTimeout = TimeSpan.FromSeconds(30),
        SystemResponseTimeout = TimeSpan.FromSeconds(30)
    }));

    void Establish()
    {
        var subscriber = Substitute.For<IReactorPageObserverSubscriber>();
        _silo.AddProbe(_ => subscriber);
        _observer.SetSubscription(subscription with { SubscriberType = typeof(IReactorPageObserverSubscriber) });
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(call =>
        {
            _partitions.Add(call.Arg<ObserverSubscriberContext>());
            return ObserverSubscriberResult.Ok(call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber);
        });
        subscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>()).Returns(call =>
        {
            _pages.Add(call.Arg<ObserverSubscriberContext>());
            return new ObserverPageResult(call.Arg<IReadOnlyList<ObserverPartitionBatch>>()
                .ToDictionary(_ => _.Partition, _ => ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber)));
        });
    }

    [Theory]
    [InlineData(false, 40, 85)]
    [InlineData(true, 40, 85)]
    [InlineData(false, 90, 115)]
    [InlineData(true, 90, 115)]
    public async Task should_clamp_the_live_wait_without_clamping_the_abandonment_hold(bool page, int seconds, int abandonAfter)
    {
        var monitor = Substitute.For<IOptionsMonitor<ChronicleOptions>>();
        monitor.CurrentValue.Returns(new ChronicleOptions { Observers = _observersConfig, ObserverSubscriberTimeouts = { [_observerKey] = seconds } });
        var provider = new ConfigurationForObserverProvider(monitor);
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(call => provider.GetFor(call.Arg<string>()));
        var now = _timeProvider.GetUtcNow();

        if (page)
        {
            await _observer.HandlePage([new("first", [EventAt(10)]), new("second", [EventAt(11)])]);
        }
        else
        {
            await _observer.Handle("first", [EventAt(10)]);
        }

        var context = (page ? _pages : _partitions).Single();
        (page ? _partitions : _pages).ShouldBeEmpty();
        context.DeliverBy.ShouldEqual(now.AddSeconds(25));
        context.AbandonAt.ShouldEqual(now.AddSeconds(abandonAfter));
    }
}
