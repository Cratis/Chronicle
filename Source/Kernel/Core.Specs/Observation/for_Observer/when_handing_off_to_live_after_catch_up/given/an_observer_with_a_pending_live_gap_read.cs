// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up.given;

public class an_observer_with_a_pending_live_gap_read : an_observer_concluding_catch_up_behind_the_tail
{
    protected readonly TaskCompletionSource<IEventCursor> _readResult = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource _reading = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish()
    {
        _log.Add(EventAt(11));
        _read = (_, _) =>
        {
            _reading.SetResult();
            return _readResult.Task;
        };
    }
}
