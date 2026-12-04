// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

/// <summary>
/// An event sequence on the real grain state write path whose storage refuses every state write once told to, as the
/// namespace fence does for an activation loaded in an incarnation that has been replaced.
/// </summary>
public class a_log_whose_state_writes_are_refused_by_the_fence : an_event_sequence
{
    protected SnapshottingSequenceStorage _snapshots;
    protected bool _refuseWrites;
    protected int _refusedWrites;

    /// <summary>
    /// Gets the error the storage throws. Orleans wraps storage failures, so specs override this to throw the wrapped form.
    /// </summary>
    protected virtual Exception Refusal => new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch);
    protected virtual EventSequenceMutationEpoch InitialMutationEpoch => EventSequenceMutationEpoch.Initial;
    protected virtual bool RefuseFromActivation => false;

    protected override async Task<EventSequence> CreateEventSequence()
    {
        _silo = new();
        ConfigureSilo();
        _refuseWrites = RefuseFromActivation;
        _snapshots = new(_ => Task.CompletedTask)
        {
            BeforeWrite = () =>
            {
                if (!_refuseWrites) return Task.CompletedTask;
                _refusedWrites++;
                return Task.FromException(Refusal);
            }
        };
        _silo.Options.StorageFactory = _ => _snapshots;
        _stateStorage = _silo.StorageManager.GetStorage<EventSequenceState>(typeof(EventSequence).FullName!);
        _stateStorage.State.ConstraintIndexWatermark = EventSequenceNumber.First;
        _stateStorage.State.MutationEpoch = InitialMutationEpoch;
        return await base.CreateEventSequence();
    }
}
