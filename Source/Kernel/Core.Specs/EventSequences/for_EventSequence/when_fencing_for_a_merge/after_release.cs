// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class after_release : given.an_event_sequence
{
    readonly Guid _token = Guid.NewGuid();
    AppendResult _result;

    async Task Establish() => await _eventSequence.FenceForMerge(_token, [_eventSourceId]);

    async Task Because()
    {
        await _eventSequence.ReleaseMergeFence(_token);
        _result = await AppendAnEvent();
    }

    [Fact] void should_allow_appends_to_the_released_source() => _result.IsSuccess.ShouldBeTrue();
}
