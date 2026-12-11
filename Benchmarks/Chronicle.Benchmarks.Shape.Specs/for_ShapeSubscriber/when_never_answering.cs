// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeSubscriber;

public class when_never_answering : Specification
{
    ShapeSubscriber _subscriber = null!;

    void Establish() => _subscriber = ShapeSubscriber.NeverAnswering();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_wait_for_cancellation_without_answering(bool reducer)
    {
        using var cancellation = new CancellationTokenSource();

        Task answer = reducer
            ? _subscriber.Answer(new ReduceOperationMessage(), cancellation.Token)
            : _subscriber.Answer(new EventsToObserve(), cancellation.Token);

        answer.IsCompleted.ShouldBeFalse();
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => answer.WaitAsync(TimeSpan.FromSeconds(5)));
        answer.IsCanceled.ShouldBeTrue();
    }
}
