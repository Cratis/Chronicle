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
    // Ownership lasts as long as this silo's pipeline manager, even if its reusable pipeline cache is cleared.
    static readonly ConditionalWeakTable<IProjectionPipelineManager, LocalProjectionReplays> _registries = new();
    readonly ConcurrentDictionary<ObserverKey, Owner> _owners = new();

    internal static LocalProjectionReplays For(IProjectionPipelineManager manager) => _registries.GetValue(manager, static _ => new());

    internal Owner? Find(ObserverKey key) => _owners.GetValueOrDefault(key);

    internal bool Reserve(ObserverKey key, Owner owner) => _owners.TryAdd(key, owner);

    internal void Release(ObserverKey key, Owner owner) => _owners.TryRemove(new(key, owner));

    internal sealed class Owner(ProjectionPipelineBinding binding, Guid? jobId)
    {
        // Handler and subscribers run on different Orleans schedulers; the gate only protects the lease count.
        readonly Lock _gate = new();
        TaskCompletionSource? _idle;
        int _deliveries;
        bool _open;

        internal ProjectionPipelineBinding Binding { get; } = binding;

        internal Guid? JobId { get; } = jobId;

        internal bool IsOpen
        {
            get
            {
                lock (_gate) return _open && HasReplaySession();
            }
        }

        internal bool MatchesOperation(Guid? caller) => JobId is null || caller is null || JobId == caller;

        // An epoch-less replay uses the local session, but a known epoch must identify that session.
        internal bool MatchesDelivery(Guid? epoch) => epoch is null || epoch == JobId;

        internal bool Reopen()
        {
            lock (_gate) return _open = HasReplaySession();
        }

        internal void Open()
        {
            lock (_gate) _open = true;
        }

        internal IDisposable? EnterDelivery(Guid? epoch)
        {
            lock (_gate)
            {
                if (!_open || !MatchesDelivery(epoch) || !HasReplaySession()) return null;
                _deliveries++;
                return new Delivery(this);
            }
        }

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
