// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many;

/// <summary>
/// Only an erasure without a new key is final. For anything else a later attempt can succeed, so it must not look the same.
/// </summary>
public class and_a_value_cannot_be_protected : given.an_event_sequence_with_event_type_cycles
{
    const string Unreadable = "unreadable-source";
    const string Reopened = "reopened-source";

    AppendManyResult _reopenedResult;

    void Establish()
    {
        ProtectingFailsWith(Unreadable, new TimeoutException());
        ProtectingFailsWith(Reopened, new EncryptionKeyErased(Reopened, EncryptionKeyErasure.Covering(null, []) with { NewKeyAllowed = true }));
    }

    async Task Because()
    {
        _result = await Append(Unreadable);
        _reopenedResult = await Append(Reopened);
    }

    [Fact] void should_refuse_when_the_key_storage_cannot_be_read() => _result.HasErrors.ShouldBeTrue();
    [Fact] void should_not_report_an_erased_key_when_the_key_storage_cannot_be_read() => _result.RefusedByErasedKey.ShouldBeFalse();
    [Fact] void should_refuse_when_a_new_key_is_allowed() => _reopenedResult.HasErrors.ShouldBeTrue();
    [Fact] void should_not_report_an_erased_key_when_a_new_key_is_allowed() => _reopenedResult.RefusedByErasedKey.ShouldBeFalse();

    void ProtectingFailsWith(string source, Exception error) =>
        _complianceManager.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), source, Arg.Any<JsonObject>())
            .Returns(Task.FromException<JsonObject>(new SchemaMetadataActionFailed(SchemaMetadataActionFailed.ApplyAction, "name", source, error)));

    Task<AppendManyResult> Append(string source) => _eventSequence.AppendMany(
        [EventFor(Covered, source)], CorrelationId.New(), [], Identity.System, new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>()));
}
