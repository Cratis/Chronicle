// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load.for_KernelLoad;

public class when_a_key_is_over_the_pending_limit : given.a_kernel_load_with_pending_operations
{
    string _reason;

    void Establish() => FillExportSlots();

    void Because()
    {
        // These pairs have not occupied a metric bucket yet. The readiness reason must still rank them.
        foreach (var (method, caller, count) in new[] { ("Handle", "queue", 5), ("Handle", "service", 4), ("GetState", "observer", 3), ("CheckHealth", "service", 2) })
        {
            for (var call = 0; call < count; call++)
            {
                BeginPending(method, caller);
            }
        }

        _reason = _load.Reasons.Single();
    }

    [Fact] void should_name_the_exact_top_three_operations_in_the_reason()
    {
        _reason.ShouldContain("Handle from queue 5, Handle from service 4, GetState from observer 3");
        _reason.ShouldNotContain("CheckHealth from service");
    }
}
