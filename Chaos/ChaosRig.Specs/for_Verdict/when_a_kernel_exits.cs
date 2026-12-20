// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Xunit;

namespace Cratis.Chronicle.Chaos.for_Verdict;

/// <summary>
/// Specifies which kernel exits are expected during storage faults.
/// </summary>
public class when_a_kernel_exits : given.a_snapshot
{
    [Theory]
    [InlineData("Process terminated. Single-writer lease expired for kernel; the process did not stop safely.", true, false, 0)]
    [InlineData("Process terminated. Single-writer lease expired for kernel; the process did not stop safely.", false, false, 1)]
    [InlineData("Process terminated. Single-writer lease expired for kernel; the process did not stop safely.", true, true, 1)]
    [InlineData("Single-writer lease lost for kernel", true, false, 1)]
    void should_accept_only_verified_fencing_followed_by_restoration(string logs, bool restored, bool oomKilled, int exitCode)
    {
        var result = Verdict.Compare(Input with { KernelExits = [new(134, oomKilled, KernelExit.HasLeaseFailFast(logs)) { Restored = restored }] });

        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(exitCode == 0 ? 1 : 0, result.ExpectedFencingRecoveries);
    }
}
