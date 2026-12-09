// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelStorage;

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Testing.EventSequences;
using Cratis.Chronicle.Testing.EventSequences.for_EventScenario;
using KernelStorage::Cratis.Chronicle.Storage.Compliance;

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
    string _otherFingerprint;
    IEnumerable<string> _erasedSubjectEmails;
    string _otherSubjectEmail;

    async Task Establish()
    {
        (await _store.EventLog.Append(_erasedSubject, new MemberEnrolledWithEmail(ErasedEmail))).ShouldBeSuccessful();
        (await _store.EventLog.Append(_otherSubject, new MemberEnrolledWithEmail(OtherEmail))).ShouldBeSuccessful();

        var keys = _store.TestingStore.Compliance.KeyStorage;
        _erasedFingerprint = (await keys.GetFor(_store.Name.Value, _store.Namespace.Value, _erasedSubject.Value)).Fingerprint;
        _otherFingerprint = (await keys.GetFor(_store.Name.Value, _store.Namespace.Value, _otherSubject.Value)).Fingerprint;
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
    }

    [Fact] void should_reuse_initial_key_material_across_subjects() => _erasedFingerprint.ShouldEqual(_otherFingerprint);
    [Fact] void should_release_only_new_data_for_the_erased_subject() => Assert.Equal([string.Empty, NewEmail], _erasedSubjectEmails);
    [Fact] void should_keep_the_other_subjects_data_readable() => _otherSubjectEmail.ShouldEqual(OtherEmail);

    public void Dispose() => _store.Dispose();
}
