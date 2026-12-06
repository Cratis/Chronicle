// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.AspNetCore.DataProtection;

namespace Cratis.Chronicle.Security.for_KernelEventProof;

public class when_verifying_a_slot_bound_proof : given.a_kernel_event_proof
{
    const string Store = "store";
    const string Body = "body";
    static readonly Concepts.EventStoreNamespaceName _namespace = "namespace";

    string _slot;
    bool _roundTrip;
    bool[] _mismatches;
    bool _slotProofAsLegacy;

    void Establish() => _slot = _proof.Sign(Store, _namespace, EventSequenceId.System, _type, _source, _predecessor, Body);

    void Because()
    {
        _roundTrip = _proof.Verify(Store, _namespace, EventSequenceId.System, _type, _source, _predecessor, Body, _slot);
        _mismatches =
        [
            _proof.Verify("other", _namespace, EventSequenceId.System, _type, _source, _predecessor, Body, _slot),
            _proof.Verify(Store, "other", EventSequenceId.System, _type, _source, _predecessor, Body, _slot),
            _proof.Verify(Store, _namespace, EventSequenceId.Log, _type, _source, _predecessor, Body, _slot),
            _proof.Verify(Store, _namespace, EventSequenceId.System, typeof(UserRevokedAdministrator).GetEventType(), _source, _predecessor, Body, _slot),
            _proof.Verify(Store, _namespace, EventSequenceId.System, _type, "other", _predecessor, Body, _slot),
            _proof.Verify(Store, _namespace, EventSequenceId.System, _type, _source, EventSequenceNumber.First, Body, _slot),
            _proof.Verify(Store, _namespace, EventSequenceId.System, _type, _source, _predecessor, "other", _slot),
            _proof.Verify(Store, _namespace, EventSequenceId.System, _type, _source, _predecessor, Body, "garbage"),
            _proof.Verify(Store, _namespace, EventSequenceId.System, _type, _source, _predecessor, Body, null),
            _proof.Verify(Store, _namespace, EventSequenceId.System, _type, _source, _predecessor, Body, _signed),
            new KernelEventProof(new EphemeralDataProtectionProvider()).Verify(Store, _namespace, EventSequenceId.System, _type, _source, _predecessor, Body, _slot)
        ];
        _slotProofAsLegacy = _proof.Verify(_type, _source, _predecessor, Body, _slot);
    }

    [Fact] void should_accept_the_original_slot() => _roundTrip.ShouldBeTrue();
    [Fact] void should_reject_every_relocation_and_forgery() => _mismatches.ShouldEachConformTo(value => !value);
    [Fact] void should_not_accept_a_slot_proof_as_a_legacy_proof() => _slotProofAsLegacy.ShouldBeFalse();
}
