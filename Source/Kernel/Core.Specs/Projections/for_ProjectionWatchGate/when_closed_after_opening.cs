// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionWatchGate;

public class when_closed_after_opening : Specification
{
    ProjectionWatchGate _gate;
    SettableTimeProvider _time;

    void Establish()
    {
        _time = new SettableTimeProvider();
        _gate = new(_time);
        _gate.Open(TimeSpan.FromSeconds(90));
        _time.Seconds += 31;
    }

    void Because() => _gate.Close();

    [Fact] void should_be_closed() => _gate.IsOpen.ShouldBeFalse();
    [Fact] void should_be_known_closed() => _gate.IsKnownClosed.ShouldBeTrue();
}
