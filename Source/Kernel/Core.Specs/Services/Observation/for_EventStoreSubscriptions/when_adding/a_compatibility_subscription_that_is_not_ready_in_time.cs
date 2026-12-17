// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;
using Microsoft.Extensions.Logging;
using KernelEventStoreSubscriptions = Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class a_compatibility_subscription_that_is_not_ready_in_time : a_service_that_can_add
{
    readonly CollectingLogger _logger = new();
    Exception _exception;

    private protected override ILogger<KernelEventStoreSubscriptions> Logger => _logger;

    void Establish() => _observer.IsSubscriptionEstablished().Returns(false);

    async Task Because() => _exception = await Catch.Exception(() => _service.Add(Request(Source, new Contracts.Events.EventType { Id = "an-event", Generation = 1 })));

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
