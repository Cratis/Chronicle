// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_parking_a_future_that_holds_its_content;

[PerFactSpecificationLifecycle]
public class and_a_lookup_fails : given.a_pending_future_with_content
{
    public enum Failure
    {
        Read = 0,
        CancelledRead = 1,
        Erasure = 2,
        CancelledErasure = 3
    }

    [Theory]
    [InlineData(Failure.Read)]
    [InlineData(Failure.CancelledRead)]
    [InlineData(Failure.Erasure)]
    [InlineData(Failure.CancelledErasure)]
    public async Task should_leave_the_future_exactly_as_it_was(Failure failure)
    {
        // The message names the person, as the message of a key store can.
        var exception = failure is Failure.CancelledRead or Failure.CancelledErasure
            ? (Exception)new OperationCanceledException(Person)
            : new InvalidOperationException(Person);
        if (failure is Failure.Read or Failure.CancelledRead)
        {
            _readFailure = exception;
        }
        else
        {
            FailErasureLookups(exception);
        }

        await ParkFuture();

        _isParked.ShouldBeFalse();
        (await Parked()).Length.ShouldEqual(0);
        (await Pending()).Single().ShouldEqual(_future);
        (await _grain.GetFutures()).Single().Id.ShouldEqual(_future.Id);
        Logged().ShouldContain(_future.Id.Value.ToString());
        Logged().Contains("fictional-").ShouldBeFalse();
    }
}
