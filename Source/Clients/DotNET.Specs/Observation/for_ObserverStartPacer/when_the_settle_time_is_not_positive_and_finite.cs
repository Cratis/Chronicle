// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer;

public class when_the_settle_time_is_not_positive_and_finite : given.a_start_pacer
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    void should_refuse_zero_or_infinite_settle_time(int milliseconds)
    {
        var error = Catch.Exception(() => _ = new ObserverStartPacer(
            new() { StartSettleTime = TimeSpan.FromMilliseconds(milliseconds) }, _clock, () => 0));

        ((ArgumentOutOfRangeException)error).ParamName.ShouldEqual(nameof(ObserverStartPacingOptions.StartSettleTime));
    }
}
