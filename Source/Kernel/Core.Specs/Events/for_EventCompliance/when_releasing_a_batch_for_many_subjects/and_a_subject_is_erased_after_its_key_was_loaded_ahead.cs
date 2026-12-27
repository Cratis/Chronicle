// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_a_subject_is_erased_after_its_key_was_loaded_ahead : given.a_batch_for_many_subjects
{
    AppendedEvent[] _released;
    bool _erased;

    void Establish()
    {
        _readFence = subject => Task.FromResult(_erased && subject == SubjectAt(0) ? new EncryptionKeyErasure(_pair.Revision, [_pair.Key.Fingerprint], false, 1) : null);
        _onKeyRead = subject =>
        {
            if (subject != SubjectAt(1)) return;
            _erased = true;
            _clock.Advance(Grace);
        };
    }

    async Task Because() => _released = await Release(Events(2));

    [Fact] void should_have_loaded_the_key_ahead() => _earlyKeyLoads[SubjectAt(0)].ShouldEqual(1);
    [Fact] void should_not_release_the_value_of_the_erased_subject() => NameIn(_released[0]).ShouldEqual(string.Empty);
    [Fact] void should_release_the_value_of_the_other_subject() => NameIn(_released[1]).ShouldEqual(PlainValue);
}
