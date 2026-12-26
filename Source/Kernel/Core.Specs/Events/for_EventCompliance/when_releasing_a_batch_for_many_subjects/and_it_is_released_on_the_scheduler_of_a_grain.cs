// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_it_is_released_on_the_scheduler_of_a_grain : given.a_batch_for_many_subjects
{
    readonly TaskScheduler _grain = new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler;
    readonly ConcurrentBag<TaskScheduler> _loadedOn = [];
    AppendedEvent[] _released;

    void Establish()
    {
        _readFence = _ => Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), TimeProvider.System);
            return (EncryptionKeyErasure?)null;
        });
        _onKeyRead = _ => _loadedOn.Add(TaskScheduler.Current);
    }

    async Task Because() => _released = await Task.Factory.StartNew(() => Release(Events(2)), CancellationToken.None, TaskCreationOptions.None, _grain).Unwrap();

    [Fact] void should_load_every_key_on_that_scheduler() => _loadedOn.ShouldEqual([_grain, _grain]);
    [Fact] void should_release_every_value() => _released.Select(NameIn).ShouldEqual([PlainValue, PlainValue]);
}
