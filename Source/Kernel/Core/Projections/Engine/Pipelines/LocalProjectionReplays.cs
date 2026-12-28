// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections.Engine.Graphs;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>Holds locally admitted whole replays independently of the current and bulk-draining bindings.</summary>
internal sealed class LocalProjectionReplays
{
    /// <summary>Ownership lasts as long as the silo's pipeline manager, even if its reusable pipeline cache is cleared.</summary>
    static readonly ConditionalWeakTable<IProjectionPipelineManager, LocalProjectionReplays> _registries = new();
    readonly ConcurrentDictionary<ObserverKey, Owner> _owners = new();

    /// <summary>Gets the replay registry for the lifetime of a pipeline manager.</summary>
    /// <param name="manager">The silo-local pipeline manager.</param>
    /// <returns>The manager's replay registry.</returns>
    internal static LocalProjectionReplays For(IProjectionPipelineManager manager) => _registries.GetValue(manager, static _ => new());

    /// <summary>Finds the local reservation for an observer.</summary>
    /// <param name="key">The observer key.</param>
    /// <returns>The reservation, if present.</returns>
    internal Owner? Find(ObserverKey key) => _owners.GetValueOrDefault(key);

    /// <summary>Reserves the pipeline before replay admission begins.</summary>
    /// <param name="key">The observer key.</param>
    /// <param name="owner">The proposed replay owner.</param>
    /// <returns>Whether the reservation was acquired.</returns>
    internal bool Reserve(ObserverKey key, Owner owner) => _owners.TryAdd(key, owner);

    /// <summary>Releases the reservation only if it still belongs to this owner.</summary>
    /// <param name="key">The observer key.</param>
    /// <param name="owner">The replay owner being released.</param>
    internal void Release(ObserverKey key, Owner owner) => _owners.TryRemove(new(key, owner));

    /// <summary>A whole replay's reserved pipeline and delivery leases.</summary>
    /// <param name="binding">The pipeline reserved for the replay.</param>
    /// <param name="jobId">The replay job, when known.</param>
    internal sealed class Owner(ProjectionPipelineBinding binding, Guid? jobId)
    {
        /// <summary>Protects the delivery leases across the handler and subscriber schedulers.</summary>
        readonly Lock _gate = new();
        TaskCompletionSource? _idle;
        int _deliveries;
        bool _open;

        /// <summary>Gets the pipeline reserved for this replay.</summary>
        internal ProjectionPipelineBinding Binding { get; } = binding;

        /// <summary>Gets the job that admitted this replay, when known.</summary>
        internal Guid? JobId { get; } = jobId;

        /// <summary>Gets a value indicating whether the replay session still accepts deliveries.</summary>
        internal bool IsOpen
        {
            get
            {
                lock (_gate) return _open && HasReplaySession();
            }
        }

        /// <summary>Checks that a replay lifecycle operation does not belong to a different job.</summary>
        /// <param name="caller">The calling job, if known.</param>
        /// <returns>Whether the operation may use this reservation.</returns>
        internal bool MatchesOperation(Guid? caller) => JobId is null || caller is null || JobId == caller;

        /// <summary>Accepts epoch-less delivery or delivery whose epoch identifies this session.</summary>
        /// <param name="epoch">The delivered replay epoch, if known.</param>
        /// <returns>Whether the delivery belongs to this replay.</returns>
        internal bool MatchesDelivery(Guid? epoch) => epoch is null || epoch == JobId;

        /// <summary>Resumes delivery after unsuccessful settlement if the replay session survived.</summary>
        /// <returns>Whether delivery resumed.</returns>
        internal bool Reopen()
        {
            lock (_gate) return _open = HasReplaySession();
        }

        /// <summary>Enables deliveries after replay admission.</summary>
        internal void Open()
        {
            lock (_gate) _open = true;
        }

        /// <summary>Acquires a lease that prevents settlement until delivery completes.</summary>
        /// <param name="epoch">The delivered replay epoch, if known.</param>
        /// <returns>The lease, or null if this session cannot accept the delivery.</returns>
        internal IDisposable? EnterDelivery(Guid? epoch)
        {
            lock (_gate)
            {
                if (!_open || !MatchesDelivery(epoch) || !HasReplaySession()) return null;
                _deliveries++;
                return new Delivery(this);
            }
        }

        /// <summary>Stops accepting deliveries before replay settlement.</summary>
        /// <returns>A task that completes when outstanding leases have been released.</returns>
        internal Task StopDeliveries()
        {
            lock (_gate)
            {
                _open = false;
                return _deliveries == 0 ? Task.CompletedTask : (_idle ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
            }
        }

        bool HasReplaySession() => Binding.Pipeline switch
        {
            ProjectionPipeline pipeline => pipeline.IsReplaying(),
            GraphProjectionPipeline pipeline => pipeline.HasReplaySession(),
            _ => true
        };

        void ExitDelivery()
        {
            lock (_gate)
            {
                if (--_deliveries != 0 || _idle is null) return;
                _idle.SetResult();
                _idle = null;
            }
        }

        sealed class Delivery(Owner owner) : IDisposable
        {
            public void Dispose() => owner.ExitDelivery();
        }
    }
}
