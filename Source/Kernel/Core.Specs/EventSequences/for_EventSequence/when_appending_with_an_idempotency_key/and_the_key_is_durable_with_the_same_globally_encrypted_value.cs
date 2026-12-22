// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences.Idempotency;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_the_key_is_durable_with_the_same_globally_encrypted_value : given.an_event_sequence_with_idempotency_keys
{
    async Task Establish()
    {
        await Protect();
        var identifier = EncryptedValueKeyIdentifiers.ForGlobal();
        var location = new ProtectedValueLocation("name", ProtectionKind.EncryptedGlobal, identifier, _request.Content["name"].DeepClone());
        var use = new ProtectedValueUse("name", ProtectionKind.EncryptedGlobal, location.Plaintext, new(ProtectionKind.EncryptedGlobal, identifier, _protectingKey, EncryptionKeyRevision.Initial));
        _complianceManager.LocateProtectedValues(Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<System.Text.Json.Nodes.JsonObject>()).Returns([location]);
        Durable(fingerprint: AppendFingerprint.Compute(Input(_request, [location]), [use]).GetResult().Format());
        await _backingKeys.SaveFor(EncryptedValueKeyIdentifiers.GlobalEventStore, EncryptedValueKeyIdentifiers.GlobalNamespace, identifier, _protectingKey, EncryptionKeyRevision.Initial);
    }

    async Task Because() => _result = await AppendKeyed();

    [Fact] void should_report_already_appended() => _result.Outcome.ShouldEqual(AppendOutcome.AlreadyAppended);
    [Fact] void should_return_the_stored_slot() => _result.Result.SequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] async Task should_not_write() => await ShouldNotWrite();
}
