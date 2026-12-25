// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_loaded_keys_are_not_kept : given.a_batch_for_many_subjects
{
    AppendedEvent[] _released;

    protected override bool KeepsLoadedKeys => false;

    async Task Because() => _released = await Release(Events(2));

    [Fact] void should_not_load_any_key_ahead() => _earlyKeyLoads.ShouldBeEmpty();
    [Fact] void should_load_every_key_once() => _keyLoads.Values.ShouldEqual(1, 1);
    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual([PlainValue, PlainValue]);
}
