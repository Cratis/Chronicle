// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverReconnectWave;

public class when_a_handler_enters_after_a_wave_ended : Specification
{
    readonly ObserverReconnectWave _wave = new();
    int? _reopened;

    void Establish()
    {
        _wave.Enter();
        _ = _wave.Leave(reopened: true);
    }

    void Because()
    {
        _wave.Enter();
        _reopened = _wave.Leave(reopened: true);
    }

    [Fact] void should_not_carry_over_the_previous_count() => _reopened.ShouldEqual(1);
}
