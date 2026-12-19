// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationOptions;

/// <summary>Specifies invalid settings that must not start a run.</summary>
public class when_rejecting_invalid_options : Specification
{
    Func<string[], CalibrationOptions> _parse = null!;

    void Because() => _parse = CalibrationOptions.Parse;

    [Theory]
    [InlineData("--scenario", "all")]
    [InlineData("--memory-limit-bytes", "0")]
    [InlineData("--cohort-size", "-1")]
    [InlineData("--events-per-second", "1001")]
    [InlineData("--sample-interval", "0.0001s")]
    [InlineData("--duration", "4d")]
    [InlineData("--deadline", "2000h")]
    [InlineData("--headroom", "0.9")]
    [InlineData("--headroom", "NaN")]
    [InlineData("--keep-containers", "true")]
    void should_reject_invalid_values(string flag, string value) => Assert.Throws<InvalidCalibrationOption>(() => _parse([flag, value]));

    [Fact] void should_reject_a_missing_value() => Assert.Throws<InvalidCalibrationOption>(() => _parse(["--duration"]));
    [Fact] void should_reject_repeating_an_option() => Assert.Throws<InvalidCalibrationOption>(() => _parse(["--scenario", "healthy", "--scenario", "one-silo"]));
}
