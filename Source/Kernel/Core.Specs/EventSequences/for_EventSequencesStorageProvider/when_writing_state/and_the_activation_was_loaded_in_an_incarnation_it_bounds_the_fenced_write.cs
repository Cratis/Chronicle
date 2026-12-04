// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state;

public class and_the_activation_was_loaded_in_an_incarnation_it_bounds_the_fenced_write : given.a_provider_with_fenced_storage
{
    DateTimeOffset _before;
    DateTimeOffset _after;

    void Establish() => state.State.ActivationIncarnation = incarnation;

    async Task Because()
    {
        _before = DateTimeOffset.UtcNow;
        await Write();
        _after = DateTimeOffset.UtcNow;
    }

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_fence_on_the_activation_incarnation() => _contexts.Select(_ => _.ActivationIncarnation).ShouldContainOnly(incarnation);
    [Fact] void should_give_the_write_a_deadline_of_about_ten_seconds() => (_contexts.Single().Deadline >= _before.AddSeconds(10) && _contexts.Single().Deadline <= _after.AddSeconds(10)).ShouldBeTrue();
}
