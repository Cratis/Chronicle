// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many;

public class and_the_key_of_one_subject_was_erased : given.an_event_sequence_with_event_type_cycles
{
    const string Erased = "erased-source";

    void Establish()
    {
        _complianceManager.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Erased, Arg.Any<JsonObject>())
            .Returns(Task.FromException<JsonObject>(new SchemaMetadataActionFailed(
                SchemaMetadataActionFailed.ApplyAction, "name", Erased, new EncryptionKeyErased(Erased, EncryptionKeyErasure.Covering(null, [])))));
        _events = [EventFor(Covered, "other-source"), EventFor(Covered, Erased)];
    }

    async Task Because() => _result = await _eventSequence.AppendMany(
        _events, CorrelationId.New(), [], Identity.System, new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>()));

    [Fact] void should_refuse_with_one_error() => _result.Errors.Count().ShouldEqual(1);
    [Fact] void should_report_the_erased_key_as_the_cause() => _result.RefusedByErasedKey.ShouldBeTrue();
    [Fact] void should_refuse_the_entire_batch() => _eventSequenceStorage.DidNotReceive().AppendMany(Arg.Any<IEnumerable<EventToAppendToStorage>>());
}
