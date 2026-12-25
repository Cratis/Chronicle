// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_a_subject_is_erased_after_its_record_was_read_ahead : given.a_batch_for_many_subjects
{
    AppendedEvent[] _released;
    bool _erased;

    protected override bool KeepsLoadedKeys => false;

    void Establish()
    {
        _readFence = subject => Task.FromResult(_erased && subject == SubjectAt(1) ? new EncryptionKeyErasure(_pair.Revision, [_pair.Key.Fingerprint], false, 1) : null);
        _onKeyRead = subject => _erased |= subject == SubjectAt(0);
        _loadRecordedKey = subject => _erased && subject == SubjectAt(1) ? null : _pair;
    }

    async Task Because() => _released = await ReleaseReportingErasure(Events(2));

    [Fact] void should_release_the_value_of_the_other_subject() => NameIn(_released[0]).ShouldEqual(PlainValue);
    [Fact] void should_not_release_the_value_of_the_erased_subject() => NameIn(_released[1]).ShouldEqual(string.Empty);
    [Fact] void should_report_the_value_as_erased() => _released[1].ErasedProperties.ShouldNotBeEmpty();
}
