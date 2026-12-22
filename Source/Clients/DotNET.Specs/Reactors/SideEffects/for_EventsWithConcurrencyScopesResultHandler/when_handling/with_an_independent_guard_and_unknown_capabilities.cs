// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSequences.for_EventSequence.when_immediate_appends_are_refused.given;

namespace Cratis.Chronicle.Reactors.SideEffects.for_EventsWithConcurrencyScopesResultHandler.when_handling;

public class with_an_independent_guard_and_unknown_capabilities : a_unit_with_native_sequence
{
    ReactorContext _context;

    void Establish()
    {
        ((IKernelCapabilities)_connection).CapabilitiesAreKnown.Returns(false);
        _store.EventLog.Returns(CreateLog());
        _context = new(EventContext.Empty, new object(), ReactorContextValues.Empty)
        {
            Delivery = new("reactor", "store", "tenant", EventSequenceId.Log, "target", 1UL)
        };
        ClearCalls();
    }

    async Task Because() => _error = await Catch.Exception(() => new EventsWithConcurrencyScopesResultHandler().Handle(
        _context,
        _store,
        new EventsWithConcurrencyScopes(
            [new("target", "changed")],
            new Dictionary<EventSourceId, ConcurrencyScope> { ["dependency"] = new(7UL, "dependency") })));

    [Fact] void should_refuse_the_effect_while_capabilities_are_unknown() => _error.ShouldBeOfExactType<ReactorEffectKeysNotEstablished>();
    [Fact] void should_not_reach_the_kernel() => _sequences.ReceivedCalls().ShouldBeEmpty();
}
