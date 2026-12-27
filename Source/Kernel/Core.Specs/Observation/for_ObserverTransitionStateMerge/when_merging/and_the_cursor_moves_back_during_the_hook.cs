// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_ObserverTransitionStateMerge.when_merging;

[PerFactSpecificationLifecycle]
public class and_the_cursor_moves_back_during_the_hook : given.a_transition_hook
{
    [Theory]
    [InlineData(false, 11UL)]
    [InlineData(true, 14UL)]
    public void should_keep_the_rewound_position_unless_the_hook_started_replay(bool replayStarted, ulong expected)
    {
        _handed = _handed with { NextEventSequenceNumber = 13UL };
        _recorded = _handed with { NextEventSequenceNumber = 11UL };
        _returned = _handed with { NextEventSequenceNumber = 14UL, IsReplaying = replayStarted };

        var merged = ObserverTransitionStateMerge.Merge(_handed, _recorded, _returned);

        merged.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)expected);
    }
}
