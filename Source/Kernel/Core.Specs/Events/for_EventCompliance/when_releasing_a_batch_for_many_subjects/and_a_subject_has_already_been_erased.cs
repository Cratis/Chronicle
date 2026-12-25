// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_a_subject_has_already_been_erased : given.a_batch_for_many_subjects
{
    void Establish() => _readFence = subject => Task.FromResult(subject == SubjectAt(0) ? new EncryptionKeyErasure(_pair.Revision, [], false, 1) : null);

    async Task Because() => await Catch.Exception(() => Release(Events(2)));

    [Fact] void should_not_load_the_key_of_the_erased_subject() => _keyLoads.ContainsKey(SubjectAt(0)).ShouldBeFalse();
    [Fact] void should_load_the_key_of_the_other_subject_ahead() => _earlyKeyLoads.ContainsKey(SubjectAt(1)).ShouldBeTrue();
}
