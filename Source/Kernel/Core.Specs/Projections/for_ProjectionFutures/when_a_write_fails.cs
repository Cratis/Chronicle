// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_a_write_fails : given.a_failing_futures_storage
{
    ProjectionFuturesStamp _before;
    ProjectionFuturesSnapshot _after;
    Exception? _retryError;

    async Task Because()
    {
        _before = (await _grain.GetFuturesIfChanged(null)).Stamp;
        _error = await Catch.Exception(() => _grain.AddFuture(_future));
        _retryError = await Catch.Exception(() => _grain.AddFuture(_future));
        _after = await _grain.GetFuturesIfChanged(_before);
    }

    [Fact] void should_rethrow_the_failure() => _error.ShouldEqual(_writeFailure);
    [Fact] void should_not_treat_the_failed_future_as_held() => _retryError.ShouldEqual(_writeFailure);
    [Fact] void should_leave_the_stamp_unchanged() => _after.Futures.ShouldBeNull();
    [Fact] void should_report_no_pending_futures() => _after.Count.ShouldEqual(0);
}
