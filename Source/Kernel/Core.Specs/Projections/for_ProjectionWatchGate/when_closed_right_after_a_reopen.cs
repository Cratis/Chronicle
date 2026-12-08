// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionWatchGate;

public class when_closed_right_after_a_reopen : Specification
{
    ProjectionWatchGate _gate;
    SettableTimeProvider _time;

    void Establish()
    {
        _time = new SettableTimeProvider();
        _gate = new(_time);
        _gate.Open(TimeSpan.FromSeconds(90));
        _time.Seconds += 60;

        // The replacement activation opens; the previous activation's delayed close lands afterwards.
        _gate.Open(TimeSpan.FromSeconds(90));
        _time.Seconds++;
    }

    void Because() => _gate.Close();

    [Fact] void should_not_be_known_closed() => _gate.IsKnownClosed.ShouldBeFalse();
}
