// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_callers_give_up_waiting_and_try_again : given.a_running_inventory
{
    const int Attempts = 3;

    [Theory]
    [InlineData(1)]
    [InlineData(EventStoreCount)]
    public async Task should_complete_the_last_attempt_of_every_caller_with_one_more_inventory(int callers)
    {
        // An abandoned attempt keeps waiting on the kernel. It must not add an inventory the next attempt has to wait for.
        var attempts = Enumerable.Range(0, Attempts).Select(_ => _stores.Take(callers).Select(store => _provenance.Preserve(store)).ToArray()).ToArray();
        _release.SetResult();
        await Finish(attempts[^1]);

        _inventories.Count.ShouldEqual(2);
    }
}
