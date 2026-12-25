// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_the_same_batch_is_released_again : given.a_batch_for_many_subjects
{
    const int Subjects = 40;
    int[] _firstReads;
    int[] _firstKeyLoads;

    async Task Because()
    {
        await Release(Events(Subjects));
        _firstReads = [.. _reads.Values];
        _firstKeyLoads = [.. _keyLoads.Values];
        await Release(Events(Subjects));
    }

    [Fact] void should_read_every_record_once_the_first_time() => _firstReads.ShouldEqual(Enumerable.Repeat(1, Subjects));
    [Fact] void should_load_every_key_once_the_first_time() => _firstKeyLoads.ShouldEqual(Enumerable.Repeat(1, Subjects));
    [Fact] void should_read_every_record_once_more_the_second_time() => _reads.Values.ShouldEqual(Enumerable.Repeat(2, Subjects));
    [Fact] void should_not_load_any_key_again() => _keyLoads.Values.ShouldEqual(Enumerable.Repeat(1, Subjects));
}
