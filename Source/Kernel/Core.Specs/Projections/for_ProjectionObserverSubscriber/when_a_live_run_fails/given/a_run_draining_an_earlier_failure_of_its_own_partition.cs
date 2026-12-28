// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails.given;

public class a_run_draining_an_earlier_failure_of_its_own_partition : a_run_with_a_failing_future_acknowledgement
{
    protected FailedPartition _failure;

    protected virtual bool OutcomeUnknown => false;

    void Establish()
    {
        _failure = new FailedPartition(_partition, 4UL) { OutcomeUnknown = OutcomeUnknown, Reason = "write rejected" };
        DrainFailures(_event.Context.SequenceNumber, _failure);
    }
}
