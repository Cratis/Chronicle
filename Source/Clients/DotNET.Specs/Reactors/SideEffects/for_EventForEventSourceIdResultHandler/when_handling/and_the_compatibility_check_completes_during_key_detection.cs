// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reactors.SideEffects.for_EventForEventSourceIdResultHandler.when_handling;

public class and_the_compatibility_check_completes_during_key_detection : given.a_reactor_delivery_with_an_event_log
{
    Exception? _error;

    void Establish()
    {
        var connection = Substitute.For<IChronicleConnection, IKernelCapabilities>();
        var capabilitiesKnown = false;
        ((IKernelCapabilities)connection).CapabilitiesAreKnown.Returns(_ => capabilitiesKnown);
        _eventStore.Connection.Returns(connection);
        _eventLog.SupportsIdempotentAppends.Returns(_ =>
        {
            capabilitiesKnown = true;
            return false;
        });
    }

    async Task Because() => _error = await Catch.Exception(() => new EventForEventSourceIdResultHandler().Handle(
        _reactorContext,
        _eventStore,
        new EventForEventSourceId(_eventSourceId, new object())));

    [Fact] void should_refuse_the_effect_when_key_support_was_undetermined() => _error.ShouldBeOfExactType<ReactorEffectKeysNotEstablished>();
    [Fact] void should_not_append_the_effect() => _eventLog.DidNotReceiveWithAnyArgs().AppendMany(default!, default, default, default);
}
