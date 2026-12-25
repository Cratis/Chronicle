// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_loading_a_key_ahead_fails : given.a_batch_for_many_subjects
{
    AppendedEvent[] _released;

    void Establish() => _loadLatestKey = subject => subject == SubjectAt(0)
        ? Task.FromException<EncryptionKeyAtRevision?>(new TimeoutException())
        : Task.FromResult<EncryptionKeyAtRevision?>(_pair);

    async Task Because() => _released = await Release(Events(2));

    [Fact] void should_have_tried_to_load_it_ahead() => _earlyKeyLoads[SubjectAt(0)].ShouldEqual(1);
    [Fact] void should_load_it_again_when_it_is_needed() => _keyLoads[SubjectAt(0)].ShouldEqual(2);
    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual([PlainValue, PlainValue]);
}
