// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationOptions;

/// <summary>Specifies the default workload and infrastructure budget.</summary>
public class when_parsing_options : Specification
{
    CalibrationOptions _options = null!;

    void Because() => _options = CalibrationOptions.Parse([]);

    [Fact] void should_default_to_the_healthy_scenario() => Assert.Equal("healthy", _options.Scenario);
    [Fact] void should_cap_each_container_at_one_and_a_half_gibibytes() => Assert.Equal(1610612736, _options.MemoryLimitBytes);
    [Fact] void should_match_the_tenth_shape_reactor_count() => Assert.Equal(27, _options.CohortSize);
    [Fact] void should_sample_each_second_and_apply_default_headroom() => Assert.Equal((TimeSpan.FromSeconds(1), 1.5), (_options.SampleInterval, _options.Headroom));
}
