// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationBaseline;

/// <summary>Specifies that a failed probe counts as a readiness observation but not as a latency or memory reading.</summary>
public class when_kernel_probes_are_missing : Specification
{
    Dictionary<string, CalibrationDistribution> _baseline = null!;

    void Because() => _baseline = CalibrationBaseline.Summarize(
        [
            new(DateTimeOffset.UnixEpoch, "steady", "kernel-a", new(200, "Healthy", 5, null), new(100, 200, null)),
            new(DateTimeOffset.UnixEpoch.AddSeconds(1), "steady", "kernel-a", new(null, null, 500, "timeout"), new(null, null, "timeout"))
        ],
        []);

    [Fact] void should_include_failed_probes_in_the_readiness_share() => Assert.Equal(0.5, _baseline["kernel-a.steady.readyShare.Healthy"].Mean);
    [Fact] void should_exclude_failed_probes_from_readiness_latency() => Assert.Equal(5d, _baseline["kernel-a.readyLatencyMs"].Max);
    [Fact] void should_not_convert_missing_memory_stats_to_zero_usage() => Assert.Equal(0.5, _baseline["kernel-a.memoryFractionOfLimit"].P50);
}
