// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceSnapshot.when_observing;

public class with_wake_only_and_unclaimed_work : given.a_durable_snapshot
{
    IList<IEnumerable<OccurrenceSnapshot>> _wakes;

    void Establish() => _occurrences.GetWakeState(_occurrence.Trigger, Arg.Any<DateTimeOffset>()).Returns(Task.FromResult(new OccurrenceWakeState(1, null)));

    async Task Because() => _wakes = await OccurrenceSnapshotConverters.Observe(_storage, new(_storeName.Value, _namespace.Value, _occurrence.Trigger.Value), (WakeOnly: true, Limit: null), clock: new SteppingClock()).Take(2).ToList().ToTask().WaitAsync(TimeSpan.FromSeconds(10));

    [Fact] void should_re_signal_unchanged_claimable_work() => _wakes.Count.ShouldEqual(2);

    class SteppingClock : TimeProvider
    {
        DateTimeOffset _now = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => _now = _now.AddSeconds(6);
    }
}
