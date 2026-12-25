// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_records_expire_while_it_is_released : given.a_batch_for_many_subjects
{
    const int Subjects = 64;
    AppendedEvent[] _released;

    void Establish() => _onKeyRead = _ => _clock.Advance(TimeSpan.FromSeconds(1));

    async Task Because() => _released = await Release(Events(Subjects));

    [Fact] void should_read_a_record_at_most_early_on_use_and_before_the_hand_off() => (_reads.Values.Max() <= 3).ShouldBeTrue();
    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual(Enumerable.Repeat(PlainValue, Subjects));
}
