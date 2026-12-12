// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape.Support;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeSubscriber;

public class when_delaying : Specification
{
    static readonly TimeSpan _delay = TimeSpan.FromSeconds(2);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_answer_only_after_the_configured_delay(bool reducer)
    {
        var time = new ManualTimeProvider();
        var subscriber = ShapeSubscriber.Delaying(_delay, time);

        Task answer = reducer
            ? subscriber.Answer(new ReduceOperationMessage(), CancellationToken.None)
            : subscriber.Answer(new EventsToObserve(), CancellationToken.None);

        answer.IsCompleted.ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(1));
        answer.IsCompleted.ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(1));
        await answer.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact]
    async Task should_cancel_a_pending_answer_without_advancing_the_clock()
    {
        using var cancellation = new CancellationTokenSource();
        var subscriber = ShapeSubscriber.Delaying(_delay, new ManualTimeProvider());
        var answer = subscriber.Answer(new EventsToObserve(), cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => answer.WaitAsync(TimeSpan.FromSeconds(5)));
        answer.IsCanceled.ShouldBeTrue();
    }
}
