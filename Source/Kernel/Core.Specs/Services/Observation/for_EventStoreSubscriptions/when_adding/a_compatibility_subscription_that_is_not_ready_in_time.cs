// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using KernelEventStoreSubscriptions = Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class a_compatibility_subscription_that_is_not_ready_in_time : Specification
{
    CollectingLogger _logger;
    IEventStoreSubscriptionsManager _manager;
    KernelEventStoreSubscriptions _subject;
    Exception _exception;

    void Establish()
    {
        _logger = new();
        _manager = Substitute.For<IEventStoreSubscriptionsManager>();
        _manager.GetSubscriptionDefinitions().Returns(Task.FromResult<IEnumerable<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>>([]));
        _manager.WaitUntilSubscribed(Arg.Any<EventStoreSubscriptionId>(), Arg.Any<TimeSpan>()).Returns(Task.FromException(new TimeoutException()));

        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(Substitute.For<IEventSequence>());
        grainFactory.GetGrain<IEventStoreSubscriptionsManager>(Arg.Any<string>()).Returns(_manager);

        _subject = new KernelEventStoreSubscriptions(
            grainFactory,
            Substitute.For<IStorage>(),
            Options.Create(new ChronicleOptions()),
            logger: _logger);
    }

    async Task Because() => _exception = await Catch.Exception(() => _subject.Add(new AddEventStoreSubscriptions
    {
        TargetEventStore = "target-store",
        Subscriptions =
        [
            new Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition
            {
                Identifier = "some-subscription",
                SourceEventStore = "source-store",
                EventTypes = [new Contracts.Events.EventType { Id = "an-event", Generation = 1 }],
                GenerationDelivery = EventGenerationDelivery.Compatibility
            }
        ]
    }));

    [Fact] void should_not_fail_the_add() => _exception.ShouldBeNull();
    [Fact] void should_log_a_warning() => _logger.Levels.Count(_ => _ == LogLevel.Warning).ShouldEqual(1);

    sealed class CollectingLogger : ILogger<KernelEventStoreSubscriptions>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
    }
}
