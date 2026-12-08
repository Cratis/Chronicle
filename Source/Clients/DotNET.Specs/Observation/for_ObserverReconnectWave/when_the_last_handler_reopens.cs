// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverReconnectWave;

public class when_the_last_handler_reopens : Specification
{
    readonly ObserverReconnectWave _wave = new();
    int? _first;
    int? _last;

    void Establish()
    {
        _wave.Enter();
        _wave.Enter();
    }

    void Because()
    {
        _first = _wave.Leave(reopened: true);
        _last = _wave.Leave(reopened: true);
    }

    [Fact] void should_not_summarize_an_active_wave() => _first.ShouldBeNull();
    [Fact] void should_summarize_both_reopened_streams() => _last.ShouldEqual(2);
}
