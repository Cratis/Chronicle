// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_a_record_that_cannot_be_read_is_not_needed : given.a_batch_for_many_subjects
{
    AppendedEvent[] _released;

    void Establish() => _readFence = subject => subject == SubjectAt(1)
        ? Task.FromException<EncryptionKeyErasure?>(new EncryptionKeyFenceUnavailable(new TimeoutException()))
        : Task.FromResult<EncryptionKeyErasure?>(null);

    async Task Because() => _released = await Release(EventFor(0), EventFor(1, isProtected: false), EventFor(2));

    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual(Enumerable.Repeat(PlainValue, 3));
}
