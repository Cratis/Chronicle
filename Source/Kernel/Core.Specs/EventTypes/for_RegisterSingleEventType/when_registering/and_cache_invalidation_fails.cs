// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.EventTypes.for_RegisterSingleEventType.when_registering;

public class and_cache_invalidation_fails : Patterns.for_PatternCapture.given.a_pattern_capture_with_a_failing_namespace
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    readonly IEventTypesCacheClient _cache = Substitute.For<IEventTypesCacheClient>();
    readonly InvalidOperationException _failure = new();
    Exception _error;

    void Establish()
    {
        _eventTypes.RegisterIfAbsent(Arg.Any<EventTypeToRegister>()).Returns(new EventTypeRegistrationResult(true, []));
        _cache.Invalidate(_eventStore, "CustomerNamed").Returns(Task.FromException(_failure));
    }

    async Task Because()
    {
        var command = new RegisterSingleEventType(_eventStore, new Contracts.Events.EventTypeRegistration
        {
            Type = new() { Id = "CustomerNamed", Generation = 1 },
            Schema = "{}"
        });
        _error = await Catch.Exception(() => command.Handle(_storage, _cache, _capture, _telemetry));
    }

    [Fact] void should_return_the_original_error() => _error.ShouldEqual(_failure);
    [Fact] void should_count_a_failed_attempt_instead_of_an_application() =>
        _telemetry.Received(1).Outcome(RegistrationKind.EventTypes, KernelRegistrationOutcome.Failed);
}
