// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.when_applying;

public class and_a_filesystem_operation_stalls : given.a_dump_directory
{
    static readonly TimeSpan _specDeadline = TimeSpan.FromSeconds(5);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_continue_startup_before_io_returns_and_not_begin_another_delete(bool stallDuringDelete)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Directory.OnDispose = () => disposed.TrySetResult();
        if (stallDuringDelete)
        {
            Directory.OnDelete = _ => Stall();
        }
        else
        {
            Directory.Names = Enumerate();
        }

        var pruning = Retention.Prune(Settings(), 2, Logger);
        try
        {
            await entered.Task.WaitAsync(_specDeadline, TimeProvider.System);
            await Clock.Expire();
            await pruning.WaitAsync(_specDeadline, TimeProvider.System);

            disposed.Task.IsCompleted.ShouldBeFalse();
            Logged(LogLevel.Warning).ShouldBeTrue();
        }
        finally
        {
            release.TrySetResult();
            await disposed.Task.WaitAsync(_specDeadline, TimeProvider.System);
        }

        if (stallDuringDelete)
        {
            Deleted().ShouldEqual(Dumps[^1].Name);
        }
        else
        {
            Deleted().ShouldBeEmpty();
        }

        void Stall()
        {
            entered.TrySetResult();

            // Hold the filesystem call, not the spec or the caller waiting for retention.
            release.Task.GetAwaiter().GetResult();
        }

        IEnumerable<string> Enumerate()
        {
            foreach (var file in Dumps)
            {
                yield return file.Name;
            }

            Stall();
        }
    }
}
