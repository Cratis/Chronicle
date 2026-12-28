// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_one_waiting_caller_gives_up : given.a_running_inventory
{
    Exception? _givingUpError;
    Exception? _othersError;

    async Task Because()
    {
        using var givesUp = new CancellationTokenSource();
        var givingUp = _provenance.Preserve(_stores[1]).WaitAsync(givesUp.Token);
        var others = _stores.Skip(2).Select(store => _provenance.Preserve(store)).ToArray();
        await givesUp.CancelAsync();
        _givingUpError = await Catch.Exception(() => givingUp);
        _release.SetResult();
        _othersError = await Catch.Exception(() => Finish(others));
    }

    [Fact] void should_let_the_caller_give_up() => (_givingUpError is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_complete_the_callers_that_share_its_inventory() => _othersError.ShouldBeNull();
    [Fact] void should_not_run_another_inventory_for_them() => _inventories.Count.ShouldEqual(2);
}
