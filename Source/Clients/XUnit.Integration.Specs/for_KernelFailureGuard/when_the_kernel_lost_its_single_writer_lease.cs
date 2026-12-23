// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using System.Reflection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.XUnit.Integration.for_KernelFailureGuard;

public class when_the_kernel_lost_its_single_writer_lease : Specification
{
    string _leaseLost;
    Exception? _failure;

    void Establish() =>
        // The kernel's own message template, so that changing it there without changing the marker fails here.
        _leaseLost = typeof(KernelCore::Cratis.Chronicle.SingleWriter.SingleWriterLeaseKeeper).Assembly
            .GetType("Cratis.Chronicle.SingleWriter.SingleWriterLeaseKeeperLogging", throwOnError: true)!
            .GetMethod("LeaseLost", BindingFlags.Static | BindingFlags.NonPublic)!
            .GetCustomAttribute<LoggerMessageAttribute>()!
            .Message.Replace("{Owner}", "private-owner");

    async Task Because()
    {
        var shutdown = string.Join('\n', Enumerable.Repeat("private-shutdown " + new string('x', 300), 100));
        var guard = new KernelFailureGuard(
            "kernel",
            _ => Task.FromResult<long?>(1),
            _ => Task.FromResult($"private-before\n{_leaseLost}\n{shutdown}"),
            _ => Task.CompletedTask);
        _failure = await Catch.Exception(() => guard.Run(_ => Task.CompletedTask, () => true));
    }

    [Fact] void should_report_the_lost_lease() => _failure!.Message.ShouldContain("exited with code 1 because it lost its single-writer lease");
    [Fact] void should_redact_the_owner_and_all_other_output() => _failure!.Message.ShouldNotContain("private-");
}
