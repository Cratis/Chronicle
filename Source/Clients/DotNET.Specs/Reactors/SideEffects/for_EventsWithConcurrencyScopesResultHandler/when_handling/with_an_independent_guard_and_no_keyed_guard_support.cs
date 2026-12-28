// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSequences.for_EventSequence.when_immediate_appends_are_refused.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Reactors.SideEffects.for_EventsWithConcurrencyScopesResultHandler.when_handling;

public class with_an_independent_guard_and_no_keyed_guard_support : a_unit_with_native_sequence
{
    Result<ReactorSideEffectFailure> _result;
    ReactorContext _context;

    void Establish()
    {
        ((IKernelCapabilities)_connection).Capabilities.Returns([KernelCapabilities.IdempotentAppends]);
        _store.EventLog.Returns(CreateLog());
        _context = new(EventContext.Empty, new object(), ReactorContextValues.Empty)
        {
            Delivery = new("reactor", "store", "tenant", EventSequenceId.Log, "target", 1UL)
        };
        ClearCalls();
    }

    async Task Because() => _result = await new EventsWithConcurrencyScopesResultHandler().Handle(
        _context,
        _store,
        new EventsWithConcurrencyScopes(
            [new("target", "changed")],
            new Dictionary<EventSourceId, ConcurrencyScope> { ["dependency"] = new(7UL, "dependency") }));

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_send_the_guard_on_the_unkeyed_append() => _request.ConcurrencyScopes.ShouldContain(_ =>
        _.EventSourceId == "dependency" && _.Scope.SequenceNumber == 7UL);
}
