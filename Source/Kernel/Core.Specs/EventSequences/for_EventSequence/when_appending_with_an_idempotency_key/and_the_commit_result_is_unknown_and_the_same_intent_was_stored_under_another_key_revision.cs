// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_the_commit_result_is_unknown_and_the_same_intent_was_stored_under_another_key_revision : given.a_keyed_append_with_an_unknown_outcome
{
    async Task Establish()
    {
        await Protect();
        var winner = _durable[_key.Identity].Fingerprint;
        _storedInSlot = own => own with { Fingerprint = winner };

        var use = new ProtectedValueUse("name", ProtectionKind.Pii, _request.Content["name"]!.DeepClone(), new(ProtectionKind.Pii, _eventSourceId.Value, new([7, 8, 9], [10, 11, 12]), 2u));
        _complianceManager.ApplyReportingKeys(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => (call.Arg<JsonObject>().DeepClone().AsObject(), (IReadOnlyList<ProtectedValueUse>)[use]));
    }

    async Task Because() => _result = await AppendKeyed();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_it_as_already_appended() => _result.Outcome.ShouldEqual(AppendOutcome.AlreadyAppended);
    [Fact] async Task should_not_deliver_the_other_event_as_its_own() => await _appendedEventsQueues.DidNotReceive().Enqueue(Arg.Any<IEnumerable<AppendedEvent>>());
}
