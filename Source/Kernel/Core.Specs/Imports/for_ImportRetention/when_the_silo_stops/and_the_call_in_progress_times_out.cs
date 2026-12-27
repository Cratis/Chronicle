// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;

namespace Cratis.Chronicle.Imports.for_ImportRetention.when_the_silo_stops;

public class and_the_call_in_progress_times_out : given.an_import_retention
{
    readonly TaskCompletionSource _sweeping = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<bool> _call = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception _error;

    protected override TimeSpan SweepInterval => TimeSpan.FromMilliseconds(1);

    async Task Establish()
    {
        var import = await Import(ImportState.Staging, LongAgo);
        _grains[import].AbandonIfExpired().Returns(_ =>
        {
            _sweeping.TrySetResult();
            return _call.Task;
        });
        await StartWithTheSilo();
        await _sweeping.Task.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
    }

    async Task Because()
    {
        var stopping = StopWithTheSilo();
        _call.SetException(new TimeoutException());
        _error = await Catch.Exception(async () => await stopping.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System));
    }

    [Fact] void should_stop_without_an_error() => _error.ShouldBeNull();
}
