// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load.for_KernelLoad;

public class when_scraping_while_operations_churn : given.a_kernel_load_with_pending_operations
{
    PendingOperationScrape.Sample[] _initial;
    PendingOperationScrape.Sample[] _idle;
    PendingOperationScrape.Sample[] _expired;

    void Because()
    {
        var calls = Enumerable.Range(0, 3).Select(_ => BeginPending("Handle", "observer")).ToArray();
        _initial = Scrape();
        foreach (var call in calls)
        {
            _load.EndPending(call);
        }

        _time.Advance(TimeSpan.FromMinutes(1));
        _idle = Scrape();
        _time.Advance(TimeSpan.FromMinutes(10));
        _expired = Scrape();
    }

    [Fact] void should_keep_reporting_the_idle_pair_as_zero_within_the_hold_period()
    {
        _initial.Single().ShouldEqual(new PendingOperationScrape.Sample("Handle", "observer", "test-store", 3));
        _idle.Single().ShouldEqual(new PendingOperationScrape.Sample("Handle", "observer", "test-store", 0));
    }

    [Fact] void should_drop_the_idle_pair_after_the_hold_period() => _expired.ShouldBeEmpty();
}
