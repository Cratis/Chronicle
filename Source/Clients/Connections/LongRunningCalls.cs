// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Compliance;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Host;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Occurrences;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModelExplorer;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Contracts.Seeding;
using Cratis.Chronicle.Contracts.Sequences;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Identifies unary gRPC calls that do not get a default deadline.
/// </summary>
internal static class LongRunningCalls
{
    /// <summary>
    /// Gets the full gRPC method names of calls exempt from the default deadline.
    /// </summary>
    internal static IReadOnlySet<string> MethodNames { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Method<IObservers>(nameof(IObservers.WaitForCompletion)), // The caller owns the wait, which may be infinite.
        Method<IObservers>(nameof(IObservers.WaitForCaughtUp)), // The caller owns the wait, which may be infinite.
        Method<IServer>(nameof(IServer.ResetKernelState)), // A kernel reset can take a long time and has no CallContext.
        Method<IEventTypes>(nameof(IEventTypes.RegisterEventTypes)), // Bulk event type registration uses the connected handler budget.
        Method<IEventTypes>(nameof(IEventTypes.RegisterSingleEventType)), // Single event type registration belongs to the same startup contract.
        Method<IReadModels>(nameof(IReadModels.RegisterMany)), // Bulk read model registration uses the connected handler budget.
        Method<IReadModels>(nameof(IReadModels.RegisterSingle)), // Single read model registration belongs to the same startup contract.
        Method<IProjections>(nameof(IProjections.Register)), // Projection registration uses the connected handler budget.
        Method<IConstraints>(nameof(IConstraints.Register)), // Constraint registration uses the connected handler budget.
        Method<IEventSources>(nameof(IEventSources.RegisterEventSources)), // Event source registration uses the connected handler budget.
        Method<IEventStores>(nameof(IEventStores.RegisterDeployment)), // Deployment registration uses the connected handler budget.
        Method<IOccurrences>(nameof(IOccurrences.RegisterTriggers)), // Trigger registration uses the connected handler budget.
        Method<IEventSeeding>(nameof(IEventSeeding.SeedEvents)), // Startup seeding uses the connected handler budget.
        Method<IReadModels>(nameof(IReadModels.GetInstanceByKey)), // Immediate reducers read full history and await user code.
        Method<IReadModels>(nameof(IReadModels.GetAllInstances)), // May replay full history serially by partition or read all materialized instances.
        Method<IReadModelExplorer>(nameof(IReadModelExplorer.AllSnapshotsForReadModel)), // Projects each event or correlation in the shaping history.
        Method<IEventSequences>(nameof(IEventSequences.FromSequenceNumber)), // Reads and releases the matching sequence suffix without paging.
        Method<IEventSequences>(nameof(IEventSequences.FromSequenceNumberWithErasedProperties)), // Reads the same unpaged suffix with erasure reporting.
        Method<IEventSequences>(nameof(IEventSequences.ForEventSourceIdAndEventTypes)), // Reads and releases unpaged history with scope filters.
        Method<IEventSequences>(nameof(IEventSequences.ClosedStreams)), // Reads all matching closures even when the results are paged.
        Method<ICompliance>(nameof(ICompliance.DeleteEncryptionKey)), // Awaits the configurable revocation grace before confirming erasure.
        Method<ICompliance>(nameof(ICompliance.DeleteEncryptionKeyWithCoverage)) // Awaits the same revocation grace for the covered stores.
    };

    static string Method<TContract>(string method) => $"/{typeof(TContract).Namespace}.{typeof(TContract).Name[1..]}/{method}";
}
