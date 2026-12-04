// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering;

public class and_the_first_stream_releases_during_subscription : given.a_paced_reactor_registry
{
    bool _deliver;
    int _attempts;

    protected override int Slots => 1;

    protected override Func<Func<Task>, Task> ScheduleReconnectWork => _ => Task.CompletedTask;

    protected override IObservable<EventsToObserve> Observe() => Interlocked.Increment(ref _attempts) == 1
        ? Observable.Create<EventsToObserve>(observer =>
        {
            if (_deliver)
            {
                observer.OnNext(new EventsToObserve { Partition = "test-partition" });
            }
            else
            {
                observer.OnCompleted();
            }

            return Disposable.Empty;
        })
        : base.Observe();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_free_a_slot_for_exactly_one_more_stream(bool deliver)
    {
        _deliver = deliver;
        await _reactors.Register("first", builder => builder.On<Started>(_ => { })).WaitAsync(Deadline, TimeProvider.System);

        // Running the second registration without advancing the clock proves that the first released its slot.
        await _reactors.Register("second", builder => builder.On<Started>(_ => { })).WaitAsync(Deadline, TimeProvider.System);
        var third = _reactors.Register("third", builder => builder.On<Started>(_ => { }));
        third.IsCompleted.ShouldBeFalse();

        _clock.Advance(SettleTime);
        await third.WaitAsync(Deadline, TimeProvider.System);
    }
}
