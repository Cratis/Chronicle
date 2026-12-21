// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Specs.EventStoreSubscriptions.for_EventStoreSubscriptions.when_registering;

public class without_event_types : given.subscriptions
{
    void Establish() => _types.All.Returns(ImmutableList<EventType>.Empty);

    Task Because() => _subscriptions.Subscribe("s", "source");

    [Fact] void should_register_it_with_the_kernel() => _request.Identifier.ShouldEqual("s");
    [Fact] void should_register_it_without_event_types() => _request.EventTypes.ShouldBeEmpty();
    [Fact] void should_warn() => _logger.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ILogger.Log) && call.GetArguments()[0] is LogLevel.Warning).ShouldBeTrue();
}
