// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_loading_a_key_ahead_never_returns : given.a_batch_for_many_subjects
{
    readonly TaskCompletionSource _loadedOnUse = new(TaskCreationOptions.RunContinuationsAsynchronously);
    AppendedEvent[] _released;

    void Establish()
    {
        _loadLatestKey = subject => subject == SubjectAt(1)
            ? new TaskCompletionSource<EncryptionKeyAtRevision?>().Task
            : Task.FromResult<EncryptionKeyAtRevision?>(_pair);
        _onKeyRead = subject =>
        {
            if (subject == SubjectAt(1) && _keyLoads[subject] == 2) _loadedOnUse.TrySetResult();
        };
    }

    async Task Because()
    {
        var release = Release(Events(2));
        _clock.Advance(Grace / 2);
        await _loadedOnUse.Task.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
        for (var second = 0; second < 60 && !release.IsCompleted; second++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), TimeProvider.System);
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        _released = await release.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
    }

    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual([PlainValue, PlainValue]);
}
