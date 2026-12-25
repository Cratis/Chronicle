// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;

namespace Cratis.Chronicle.Imports.for_ImportRetention;

public class when_imports_cannot_be_swept : given.an_import_retention
{
    ImportId _timingOut;
    ImportId _cancelled;
    Exception _exception;

    async Task Establish()
    {
        _timingOut = await Import(ImportState.Staging, LongAgo);
        _cancelled = await Import(ImportState.Staging, LongAgo);
        _grains[_timingOut].AbandonIfExpired().Returns(Task.FromException<bool>(new TimeoutException()));
        _grains[_cancelled].AbandonIfExpired().Returns(Task.FromException<bool>(new TaskCanceledException()));
    }

    async Task Because() => _exception = await Catch.Exception(async () => await _retention.Sweep());

    [Fact] void should_not_fail_the_sweep() => _exception.ShouldBeNull();
    [Fact] async Task should_try_the_import_that_times_out() => await _grains[_timingOut].Received(1).AbandonIfExpired();
    [Fact] async Task should_try_the_import_whose_storage_call_is_cancelled() => await _grains[_cancelled].Received(1).AbandonIfExpired();
}
