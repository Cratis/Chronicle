// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationDistribution;

/// <summary>Specifies percentile ranks and missing readings.</summary>
public class when_summarizing_a_sample_series : Specification
{
    CalibrationDistribution _distribution = null!;

    void Because() => _distribution = CalibrationDistribution.Summarize([null, .. Enumerable.Range(1, 20).Reverse().Select(value => (double?)value)]);

    [Fact] void should_ignore_unmeasured_values() => Assert.Equal(20, _distribution.Count);
    [Fact] void should_use_nearest_rank_percentiles() => Assert.Equal((10d, 19d, 20d), (_distribution.P50, _distribution.P95, _distribution.Max));
    [Fact] void should_have_no_percentiles_for_an_unmeasured_series() => Assert.Null(CalibrationDistribution.Summarize([null]).P95);
}
