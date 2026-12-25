// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_a_subject_is_erased_after_its_event_was_released : given.a_batch_for_many_subjects
{
    const int Subjects = 40;
    AppendedEvent[] _released;
    bool _erased;
    Exception _error;

    void Establish()
    {
        _readFence = subject => Task.FromResult(_erased && subject == SubjectAt(0) ? new EncryptionKeyErasure(_pair.Revision, [], false, 1) : null);
        _onKeyRead = subject =>
        {
            if (subject != SubjectAt(Subjects - 1)) return;
            _erased = true;
            _clock.Advance(Grace);
        };
    }

    async Task Because() => _error = await Catch.Exception(async () => _released = await Release(Events(Subjects)));

    [Fact] void should_refuse_the_batch() => _error.ShouldBeOfExactType<EncryptionKeyErased>();
    [Fact] void should_not_hand_over_any_event() => _released.ShouldBeNull();
}
