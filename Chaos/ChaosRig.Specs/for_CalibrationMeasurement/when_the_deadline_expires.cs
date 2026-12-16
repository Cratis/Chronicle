// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationMeasurement;

/// <summary>Specifies censored phase observations without wall-clock sleeps.</summary>
public class when_the_deadline_expires : Specification
{
    CalibrationMeasurement _result = null!;

    async Task Because()
    {
        using var deadline = new CancellationTokenSource();
        _result = await CalibrationMeasurement.Observe(
            "marker",
            async token =>
            {
                await deadline.CancelAsync();
                token.ThrowIfCancellationRequested();
            },
            deadline.Token,
            CancellationToken.None);
    }

    [Fact] void should_record_that_the_phase_was_not_reached() => Assert.Equal("not reached", _result.Outcome);
    [Fact] void should_not_turn_the_deadline_into_a_measured_duration() => Assert.Null(_result.ElapsedMs);
    [Fact] async Task should_propagate_external_cancellation()
    {
        var cancelled = new CancellationToken(canceled: true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CalibrationMeasurement.Observe("marker", _ => Task.CompletedTask, cancelled, cancelled));
    }
}
