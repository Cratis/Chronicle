// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;
extern alias KernelStorage;

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Testing.EventSequences;
using Cratis.Chronicle.Testing.EventSequences.for_EventScenario;
using KernelStorage::Cratis.Chronicle.Storage.Compliance;
using KernelCompliance = KernelCore::Cratis.Chronicle.Compliance;

namespace Cratis.Chronicle.Testing.Events.for_EventStoreForTesting;

public class when_erasing_one_of_two_subjects : Specification, IDisposable
{
    const string ErasedEmail = "erased@example.com";
    const string OtherEmail = "other@example.com";
    const string NewEmail = "new@example.com";

    readonly EventStoreForTesting _store = new();
    readonly EventSourceId _erasedSubject = EventSourceId.New();
    readonly EventSourceId _otherSubject = EventSourceId.New();
    string _erasedFingerprint;
    string _reEnrolledFingerprint;
    EncryptionKey _otherKey;
    byte[] _erasedCiphertext;
    IEnumerable<string> _erasedSubjectEmails;
    string _otherSubjectEmail;

    async Task Establish()
    {
        var append = await _store.EventLog.Append(_erasedSubject, new MemberEnrolledWithEmail(ErasedEmail));
        append.ShouldBeSuccessful();
        (await _store.EventLog.Append(_otherSubject, new MemberEnrolledWithEmail(OtherEmail))).ShouldBeSuccessful();

        var sequence = _store.TestingStore.Store.GetNamespace(new(_store.Namespace.Value)).GetEventSequence(new(_store.EventLog.Id.Value));
        var originalEvent = await sequence.GetEventAt(new(append.SequenceNumber.Value));
        _erasedCiphertext = Convert.FromBase64String(Assert.IsType<string>(((IDictionary<string, object?>)originalEvent.Content)["emailAddress"]));

        var erasedKey = await _store.TestingStore.Compliance.KeyStorage.GetFor(_store.Name.Value, _store.Namespace.Value, _erasedSubject.Value);
        _erasedFingerprint = erasedKey.Fingerprint;
        new KernelCompliance::Encryption().Decrypt(_erasedCiphertext, erasedKey).ShouldNotBeEmpty();
    }

    async Task Because()
    {
        const string requestId = "erase-subject";
        var keys = _store.TestingStore.Compliance.KeyStorage;
        var name = _store.Name.Value;
        var ns = _store.Namespace.Value;
        var subject = _erasedSubject.Value;
        await keys.RecordErasureFor(name, ns, subject, new EncryptionKeyErasureRequest(requestId));
        await keys.DeleteThroughFor(name, ns, subject, requestId);
        await keys.ConfirmErasureFor(name, ns, subject, requestId);
        await keys.AllowNewKeyFor(name, ns, subject);
        (await _store.EventLog.Append(_erasedSubject, new MemberEnrolledWithEmail(NewEmail))).ShouldBeSuccessful();

        var erasedSubjectEvents = await _store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, _erasedSubject);
        _erasedSubjectEmails = erasedSubjectEvents.Select(_ => ((MemberEnrolledWithEmail)_.Content).EmailAddress.Value);
        var otherSubjectEvents = await _store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, _otherSubject);
        _otherSubjectEmail = ((MemberEnrolledWithEmail)otherSubjectEvents.Single().Content).EmailAddress.Value;

        _otherKey = await keys.GetFor(name, ns, _otherSubject.Value);
        _reEnrolledFingerprint = (await keys.GetFor(name, ns, subject)).Fingerprint;
    }

    [Fact] void should_use_distinct_key_material_for_each_subject() => _otherKey.Fingerprint.ShouldNotEqual(_erasedFingerprint);
    [Fact] void should_not_reuse_key_material_after_re_enrollment() => _reEnrolledFingerprint.ShouldNotEqual(_erasedFingerprint);
    [Fact] void should_not_decrypt_the_erased_ciphertext_with_the_other_subjects_key() =>
        Assert.Throws<KernelCompliance::EncryptionKeyUnwrapFailed>(() => new KernelCompliance::Encryption().Decrypt(_erasedCiphertext, _otherKey));
    [Fact] void should_release_only_new_data_for_the_erased_subject() => Assert.Equal([string.Empty, NewEmail], _erasedSubjectEmails);
    [Fact] void should_keep_the_other_subjects_data_readable() => _otherSubjectEmail.ShouldEqual(OtherEmail);

    public void Dispose() => _store.Dispose();
}
