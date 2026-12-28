// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayRestartBackoff;

public class when_holding_until_a_time : Specification
{
    static readonly DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    ReplayRestartBackoff _backoff;

    void Establish() => _backoff = new();

    void Because()
    {
        _backoff.HoldUntil(_now.AddMinutes(10));
        _backoff.HoldUntil(_now.AddMinutes(5));
    }

    [Fact] void should_not_be_due_before_the_latest_time() => _backoff.IsDue(_now.AddMinutes(9)).ShouldBeFalse();
    [Fact] void should_be_due_at_the_latest_time() => _backoff.IsDue(_now.AddMinutes(10)).ShouldBeTrue();
}
