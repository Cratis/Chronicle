// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load.for_KernelLoad;

public class when_a_dominant_pair_appears_after_the_buckets_are_full : given.a_kernel_load_with_pending_operations
{
    PendingOperationScrape.Sample[] _samples;

    void Establish() => FillExportSlots();

    void Because()
    {
        for (var call = 0; call < 50; call++)
        {
            BeginPending("Handle", "queue");
        }

        _samples = Scrape();
    }

    [Fact] void should_export_the_dominant_pair_under_its_own_name() => _samples.Single(_ => _.Method == "Handle" && _.Caller == "queue").Count.ShouldEqual(50);
    [Fact] void should_count_the_evicted_pair_under_other() => _samples.Single(_ => _.Method == "other" && _.Caller == "other").Count.ShouldEqual(1);
}
