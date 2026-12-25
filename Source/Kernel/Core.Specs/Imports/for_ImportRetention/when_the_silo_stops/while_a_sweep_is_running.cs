// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;

namespace Cratis.Chronicle.Imports.for_ImportRetention.when_the_silo_stops;

public class while_a_sweep_is_running : given.an_import_retention
{
    readonly TaskCompletionSource _sweeping = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<bool> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _swept;

    protected override TimeSpan SweepInterval => TimeSpan.FromMilliseconds(1);

    async Task Establish()
    {
        for (var count = 0; count < 2; count++)
        {
            var import = await Import(ImportState.Staging, LongAgo);
            _grains[import].AbandonIfExpired().Returns(_ =>
            {
                Interlocked.Increment(ref _swept);
                _sweeping.TrySetResult();
                return _release.Task;
            });
        }
    }

    async Task Because()
    {
        await StartWithTheSilo();
        await _sweeping.Task.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
        var stopping = StopWithTheSilo();
        _release.SetResult(true);
        await stopping.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
    }

    [Fact] void should_not_go_on_to_the_next_import() => _swept.ShouldEqual(1);
}
