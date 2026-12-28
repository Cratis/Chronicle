// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

public class a_failed_page_starting_at_the_marked_window : a_page_step_with_a_marked_window
{
    protected Catch<JobStepResult> _outcome;

    void Establish()
    {
        ArrangeMarkedWindow(checkpoint: null, namesWrite: true, acknowledged: 7UL);
        _performState.StartEventSequenceNumber = 6UL;
    }

    protected bool FailedWithTheMarkedWindow() => _outcome.TryGetException(out var error) && ReferenceEquals(error, _markedWindow);
}
