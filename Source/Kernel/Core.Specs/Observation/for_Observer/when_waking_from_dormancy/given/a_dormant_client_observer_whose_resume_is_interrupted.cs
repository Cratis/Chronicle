// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;

/// <summary>
/// The live delivery budget is lowered after the first partition of the gap was delivered, so the second one is found to need a job
/// although the gap was accepted before anything was delivered.
/// </summary>
public class a_dormant_client_observer_whose_resume_is_interrupted : a_dormant_client_observer
{
    protected readonly for_Observer.given.faultable_observer_state_storage _faultable = new();

    protected int Jobs => _jobsManager.ReceivedCalls().Count(call => call.GetArguments().FirstOrDefault() is CatchUpObserverRequest or CatchUpObserverPartitionRequest);

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState) =>
        silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    /// <summary>
    /// Runs when the observer reads the lowered budget for the partition it can not deliver.
    /// </summary>
    protected virtual void WhenInterrupted()
    {
    }

    void Establish()
    {
        Append(EventAt(0, "small"), EventAt(1), EventAt(2), EventAt(3));
        var lowered = new Observers
        {
            WriteCoalescingInterval = 0,
            IdleDeactivationAfter = 0,
            DormantAfter = DormantAfter,
            DormantResumeMaxEvents = ResumeMaxEvents,
            LiveDeliveryBudget = 2,
            DurableSubscriptions = Mode
        };
        var interrupted = false;
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(_ =>
        {
            if (_delivered.Count == 0) return _observersConfig;
            if (!interrupted)
            {
                interrupted = true;
                WhenInterrupted();
            }

            return lowered;
        });
    }
}
