// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber.when_the_client_reports_an_event_it_was_not_sent;

public class and_it_keeps_doing_so : given.a_subscriber
{
    ILogger<ReactorObserverSubscriber> _logger;

    void Establish()
    {
        _logger = Substitute.For<ILogger<ReactorObserverSubscriber>>();
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _subscriber = new(_mediator, _logger, _clock) { ImpossibleObservationWarnings = new(maximumPerWindow: 1, clock: () => 0) };
    }

    async Task Because()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var delivery = _subscriber.OnNext("partition", [AppendedEvent.EmptyWithEventSequenceNumber(7)], _context);
            _completion.SetResult(ObserverSubscriberResult.Failed(uint.MaxValue, "Handler failed"));
            await delivery;
        }
    }

    [Fact] void should_warn_once_within_the_limit() => _logger.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(ILogger.Log) && Equals(_.GetArguments()[0], LogLevel.Warning)).ShouldEqual(1);
}
