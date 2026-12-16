// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_KernelContainerEvidence;

/// <summary>
/// Specifies preserving the restart and exit evidence of an OOM-killed kernel.
/// </summary>
public class when_inspect_reports_lifecycle_evidence : Specification
{
    KernelContainerEvidence _evidence;

    void Because() => _evidence = KernelContainerEvidence.Parse("2 2026-01-23T12:34:56.123456789Z 137 true false\n")!;

    [Fact] void should_report_the_restart_count() => _evidence.RestartCount.ShouldEqual(2);
    [Fact] void should_report_the_start_generation() => _evidence.StartedAt.ShouldEqual(new DateTimeOffset(2026, 1, 23, 12, 34, 56, TimeSpan.Zero).AddTicks(1234568));
    [Fact] void should_report_the_exit_code() => _evidence.ExitCode.ShouldEqual(137);
    [Fact] void should_report_the_oom_kill() => _evidence.OOMKilled.ShouldBeTrue();
    [Fact] void should_report_the_stopped_state() => _evidence.Running.ShouldBeFalse();
}
