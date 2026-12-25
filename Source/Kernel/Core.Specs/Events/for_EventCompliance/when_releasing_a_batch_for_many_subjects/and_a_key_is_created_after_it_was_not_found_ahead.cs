// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_a_key_is_created_after_it_was_not_found_ahead : given.a_batch_for_many_subjects
{
    AppendedEvent[] _released;

    void Establish() => _loadLatestKey = subject =>
        Task.FromResult(subject == SubjectAt(0) && _earlyKeyLoads[subject] == 1 ? null : _pair);

    async Task Because() => _released = await Release(EventWithoutRecordedRevisionFor(0), EventFor(1));

    [Fact] void should_ask_the_store_again() => _earlyKeyLoads[SubjectAt(0)].ShouldEqual(2);
    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual([PlainValue, PlainValue]);
}
