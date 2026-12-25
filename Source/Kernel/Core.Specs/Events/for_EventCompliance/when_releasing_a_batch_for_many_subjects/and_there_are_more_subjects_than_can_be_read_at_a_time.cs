// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_there_are_more_subjects_than_can_be_read_at_a_time : given.a_batch_for_many_subjects
{
    const int Subjects = 64;
    readonly TaskCompletionSource[] _allStarted = [new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously)];
    readonly Lock _lock = new();
    AppendedEvent[] _released;
    int _started;
    int _running;
    int _mostRunning;
    bool _oneAtATime;

    void Establish() => _readFence = HoldUntilTheGroupHasStarted;

    async Task Because() => _released = await Release(Events(Subjects));

    [Fact] void should_read_as_many_as_allowed_at_a_time() => _mostRunning.ShouldEqual(32);
    [Fact] void should_read_every_subject_once() => (_reads.Count, _reads.Values.Max()).ShouldEqual((Subjects, 1));
    [Fact] void should_release_every_event_in_order() => _released.Select(_ => _.Context.Subject!.Value).ShouldEqual(Enumerable.Range(0, Subjects).Select(SubjectAt));
    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual(Enumerable.Repeat(PlainValue, Subjects));

    async Task<EncryptionKeyErasure?> HoldUntilTheGroupHasStarted(string subject)
    {
        TaskCompletionSource group;
        lock (_lock)
        {
            group = _allStarted[Math.Min(_started / 32, 1)];
            _started++;
            _mostRunning = Math.Max(_mostRunning, ++_running);
            if (_started % 32 == 0) group.TrySetResult();
        }

        // Reads made one at a time never fill a group; give up once instead of waiting for every one of them.
        if (!_oneAtATime)
        {
            await group.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            _oneAtATime = !group.Task.IsCompleted;
        }

        lock (_lock) _running--;
        return null;
    }
}
