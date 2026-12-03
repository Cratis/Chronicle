// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy;

public class when_configuring_the_refusal_threshold : Specification
{
    readonly SessionResetOptions _options = new();
    Exception _error;

    void Because() => _error = Catch.Exception(() => _options.RefusalThreshold = TimeSpan.FromSeconds(29));

    [Fact] void should_reject_a_threshold_below_the_floor() => _error.ShouldBeOfExactType<ArgumentOutOfRangeException>();
    [Fact] void should_keep_the_two_minute_default() => _options.RefusalThreshold.ShouldEqual(TimeSpan.FromMinutes(2));
}
