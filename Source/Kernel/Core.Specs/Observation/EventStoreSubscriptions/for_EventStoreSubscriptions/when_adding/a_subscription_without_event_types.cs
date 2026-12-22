// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;
using Microsoft.Extensions.Logging;
using KernelEventStoreSubscriptions = Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class a_subscription_without_event_types : a_service_that_can_add
{
    readonly CollectingLogger _logger = new();
    Exception _exception;

    private protected override ILogger<KernelEventStoreSubscriptions> Logger => _logger;

    async Task Because() => _exception = await Catch.Exception(() => _service.Add(Request(Source)));

    [Fact] void should_still_register_it() => AppendedRegistrations().Count().ShouldEqual(1);
    [Fact] void should_not_fail_the_add() => _exception.ShouldBeNull();
    [Fact] void should_warn_that_it_receives_every_event_type() => _logger.Messages.ShouldContain(_ => _.Contains("without event types") && _.Contains(Source));

    sealed class CollectingLogger : ILogger<KernelEventStoreSubscriptions>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Messages.Add(formatter(state, exception));
            }
        }
    }
}
