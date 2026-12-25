// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_a_subject_is_erased_after_its_key_was_loaded_ahead : given.a_batch_for_many_subjects
{
    readonly List<string> _values = [];
    bool _erased;

    void Establish()
    {
        _readFence = subject => Task.FromResult(_erased && subject == SubjectAt(0) ? new EncryptionKeyErasure(_pair.Revision, [], false, 1) : null);
        _onKeyRead = subject =>
        {
            if (subject != SubjectAt(1)) return;
            _erased = true;
            _clock.Advance(Grace);
        };
    }

    async Task Because() => await Catch.Exception(async () => _values.AddRange((await Release(Events(2))).Select(NameIn).Take(1)));

    [Fact] void should_have_loaded_the_key_ahead() => _earlyKeyLoads[SubjectAt(0)].ShouldEqual(1);
    [Fact] void should_not_release_the_value() => _values.Contains(PlainValue).ShouldBeFalse();
}
