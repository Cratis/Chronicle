// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_it_fails_while_a_read_never_returns : given.a_batch_for_many_subjects
{
    Task<AppendedEvent[]> _release;
    bool _endedBeforeTheDeadline;

    void Establish() => _readFence = subject => subject == SubjectAt(0)
        ? Task.FromException<EncryptionKeyErasure?>(new EncryptionKeyFenceUnavailable(new TimeoutException()))
        : new TaskCompletionSource<EncryptionKeyErasure?>().Task;

    async Task Because()
    {
        _release = Release(Events(2));
        _endedBeforeTheDeadline = _release.IsCompleted;
        _clock.Advance(Grace * 3);
        await Catch.Exception(() => _release.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System));
    }

    [Fact] void should_wait_for_the_read_first() => _endedBeforeTheDeadline.ShouldBeFalse();
    [Fact] void should_fail_once_the_read_has_had_its_time() => _release.IsFaulted.ShouldBeTrue();
}
