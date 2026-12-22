// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;
using static Cratis.Chronicle.Events.for_EventTypes.given.protected_event_types;

namespace Cratis.Chronicle.Events.for_EventTypes.when_registering;

public class and_the_kernel_cannot_protect_a_property_with_a_default : given.a_generator_with_protection_support
{
    ILogger<EventTypes> _logger;

    void Establish()
    {
        ((IKernelCapabilities)_eventStore.Connection).CapabilitiesAreKnown.Returns(true);
        _logger = Substitute.For<ILogger<EventTypes>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
    }

    async Task Because()
    {
        var subject = await Register(typeof(WithProtectedConcept), _logger);
        await subject.Register();
        await Register(typeof(WithProtectedConcept), _logger);
    }

    [Fact] void should_register_the_legacy_shape() => JsonSchema.FromJson(_request.Types.Single().Schema).ActualProperties["value"].ToJson().ShouldEqual(LegacyShape);
    [Fact] void should_warn_once_for_the_connection() => Warnings().Length.ShouldEqual(1);
    [Fact] void should_name_the_event_type() => Warnings()[0].ShouldContain(nameof(WithProtectedConcept));
    [Fact] void should_name_the_protected_property() => Warnings()[0].ShouldContain("$/properties/value");
    [Fact] void should_not_name_the_unprotected_property() => Warnings()[0].ShouldNotContain("other");

    string[] Warnings() => [.. _logger.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)call.GetArguments()[0]! == LogLevel.Warning)
        .Select(call => call.GetArguments()[2]!.ToString()!)];
}
