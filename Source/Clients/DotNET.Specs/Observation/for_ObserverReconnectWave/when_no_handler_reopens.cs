// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverReconnectWave;

public class when_no_handler_reopens : Specification
{
    readonly ObserverReconnectWave _wave = new();
    int? _reopened;

    void Establish() => _wave.Enter();

    void Because() => _reopened = _wave.Leave(reopened: false);

    [Fact] void should_not_summarize_the_wave() => _reopened.ShouldBeNull();
}
