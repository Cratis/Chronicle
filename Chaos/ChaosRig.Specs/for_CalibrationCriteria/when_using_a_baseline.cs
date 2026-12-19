// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationCriteria;

/// <summary>Specifies the conversion of evidence to non-binding proposals.</summary>
public class when_using_a_baseline : Specification
{
    Dictionary<string, ProposedCalibrationValue> _criteria = null!;

    void Because() => _criteria = CalibrationCriteria.Propose(CalibrationOptions.Parse(["--memory-limit-bytes", "1000"]),
        new Dictionary<string, CalibrationDistribution>
        {
            ["kernels.memoryUsageBytes"] = CalibrationDistribution.Summarize([101, 600, 701]),
            ["registration-wave.elapsedMs"] = CalibrationDistribution.Summarize(Enumerable.Range(1, 20).Select(value => (double?)value)),
            ["recovery.elapsedMs"] = CalibrationDistribution.Summarize([null])
        });

    [Fact] void should_apply_headroom_to_the_measured_p95() => Assert.Equal(28.5, _criteria["registration-waveDeadlineMs"].Value);
    [Fact] void should_round_the_required_free_margin_up_from_the_peak_usage() => Assert.Equal(351d, _criteria["requiredFreeKernelMarginBytes"].Value);
    [Fact] void should_report_actual_free_margin_separately() => Assert.Equal(299d, _criteria["observedFreeKernelMarginBytes"].Value);
    [Fact] void should_not_propose_a_deadline_without_an_observation() => Assert.Null(_criteria["recoveryDeadlineMs"].Value);
}
