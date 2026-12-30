// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Captures;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Compliance;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Host;
using Cratis.Chronicle.Contracts.Identities;
using Cratis.Chronicle.Contracts.Jobs;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Observation.Webhooks;
using Cratis.Chronicle.Contracts.Patterns;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Contracts.Recommendations;
using Cratis.Chronicle.Contracts.Security;
using Cratis.Chronicle.Contracts.Seeding;

namespace Cratis.Chronicle.Contracts;

/// <summary>
/// Defines all the Kernel services available.
/// </summary>
public interface IServices
{
    /// <summary>
    /// Gets the <see cref="ICompliance"/> service.
    /// </summary>
    ICompliance Compliance { get; }

    /// <summary>
    /// Gets the <see cref="IEventStores"/> service.
    /// </summary>
    IEventStores EventStores { get; }

    /// <summary>
    /// Gets the <see cref="INamespaces"/>  service.
    /// </summary>
    INamespaces Namespaces { get; }

    /// <summary>
    /// Gets the <see cref="IRecommendations"/> service.
    /// </summary>
    IRecommendations Recommendations { get; }

    /// <summary>
    /// Gets the <see cref="IPatterns"/> service.
    /// </summary>
    IPatterns Patterns { get; }

    /// <summary>
    /// Gets the <see cref="IIdentities"/> service.
    /// </summary>
    IIdentities Identities { get; }

    /// <summary>
    /// Gets the <see cref="Sequences.IEventSequences"/> service.
    /// </summary>
    Sequences.IEventSequences Sequences { get; }

    /// <summary>
    /// Gets the <see cref="IEventTypes"/> service.
    /// </summary>
    IEventTypes EventTypes { get; }

    /// <summary>
    /// Gets the <see cref="IConstraints"/> service.
    /// </summary>
    IConstraints Constraints { get; }

    /// <summary>
    /// Gets the <see cref="IObservers"/> service.
    /// </summary>
    IObservers Observers { get; }

    /// <summary>
    /// Gets the <see cref="IFailedPartitions"/> service.
    /// </summary>
    IFailedPartitions FailedPartitions { get; }

    /// <summary>
    /// Gets the <see cref="IReactors"/> service.
    /// </summary>
    IReactors Reactors { get; }

    /// <summary>
    /// Gets the <see cref="IReducers"/> service.
    /// </summary>
    IReducers Reducers { get; }

    /// <summary>
    /// Gets the <see cref="IProjections"/> service.
    /// </summary>
    IProjections Projections { get; }

    /// <summary>
    /// Gets the <see cref="IWebhooks"/> service.
    /// </summary>
    IWebhooks Webhooks { get; }

    /// <summary>
    /// Gets the <see cref="IExternalServices"/> service.
    /// </summary>
    IExternalServices ExternalServices { get; }

    /// <summary>
    /// Gets the <see cref="ICaptures"/> service.
    /// </summary>
    ICaptures Captures { get; }

    /// <summary>
    /// Gets the <see cref="IEventStoreSubscriptions"/> service.
    /// </summary>
    IEventStoreSubscriptions EventStoreSubscriptions { get; }

    /// <summary>
    /// Gets the <see cref="IReadModels"/> service.
    /// </summary>
    IReadModels ReadModels { get; }

    /// <summary>
    /// Gets the <see cref="ReadModelExplorer.IReadModelExplorer"/> service.
    /// </summary>
    ReadModelExplorer.IReadModelExplorer ReadModelExplorer { get; }

    /// <summary>
    /// Gets the <see cref="IMaterializedReadModels"/> service.
    /// </summary>
    IMaterializedReadModels MaterializedReadModels { get; }

    /// <summary>
    /// Gets the <see cref="IJobs"/> service.
    /// </summary>
    IJobs Jobs { get; }

    /// <summary>
    /// Gets the <see cref="IEventSeeding"/> service.
    /// </summary>
    IEventSeeding Seeding { get; }

    /// <summary>
    /// Gets the <see cref="IUsers"/> service.
    /// </summary>
    IUsers Users { get; }

    /// <summary>
    /// Gets the <see cref="IApplications"/> service.
    /// </summary>
    IApplications Applications { get; }

    /// <summary>
    /// Gets the <see cref="IServer"/> service.
    /// </summary>
    IServer Server { get; }

    /// <summary>
    /// Gets the <see cref="IConnectionService"/> service.
    /// </summary>
    IConnectionService Connections { get; }

    /// <summary>
    /// Gets the <see cref="IEventSources"/> service.
    /// </summary>
    IEventSources EventSources { get; }

    /// <summary>
    /// Gets the secrets service when supported by this service container.
    /// </summary>
    /// <exception cref="NotSupportedException">This container predates secrets.</exception>
    Secrets.ISecrets Secrets => throw new NotSupportedException("Secrets are not supported by this service container.");

    /// <summary>
    /// Gets the import sessions service.
    /// </summary>
    /// <exception cref="NotSupportedException">The service container does not provide imports.</exception>
    Imports.IImports Imports => throw new NotSupportedException("Imports are not supported by this service container.");

    /// <summary>
    /// Gets the rehearsals and branches service.
    /// </summary>
    /// <exception cref="NotSupportedException">The service container does not provide rehearsals and branches.</exception>
    Branches.IBranches Branches => throw new NotSupportedException("Rehearsals and branches are not supported by this service container.");

    /// <summary>
    /// Gets the occurrence service when supported by this service container.
    /// </summary>
    /// <exception cref="NotSupportedException">This container predates occurrence support.</exception>
    Occurrences.IOccurrences Occurrences => throw new NotSupportedException("Occurrences are not supported by this service container.");

    /// <summary>
    /// Gets the service that carries the observation of every reactor and reducer of a connection over one stream, when supported by this service container.
    /// </summary>
    /// <exception cref="NotSupportedException">This container predates multiplexed observation.</exception>
    Observation.Multiplexed.IMultiplexedObservation MultiplexedObservation => throw new NotSupportedException("Multiplexed observation is not supported by this service container.");

    /// <summary>
    /// Gets the administrator management service when supported by this service container.
    /// </summary>
    /// <exception cref="NotSupportedException">This container predates administrator management.</exception>
    Security.IAdministrators Administrators => throw new NotSupportedException("Administrators are not supported by this service container.");

    /// <summary>
    /// Gets the constraint index rebuild operator when supported by this service container.
    /// </summary>
    /// <exception cref="NotSupportedException">The service container does not provide the constraint index rebuild operator.</exception>
    Events.Constraints.Operator.IConstraintIndexes ConstraintIndexes => throw new NotSupportedException("Constraint indexes are not supported by this service container.");

    /// <summary>
    /// Gets the federation service when supported by this service container: hosted federation enrollments, redeeming an enrollment code and the enrollment status.
    /// </summary>
    /// <exception cref="NotSupportedException">This container predates federation support.</exception>
    global::Cratis.Chronicle.Contracts.Federation.IFederation Federation => throw new NotSupportedException("Federation is not supported by this service container.");

    /// <summary>
    /// Gets the <see cref="IEventStoreSubscriptionContributions"/> service.
    /// </summary>
    /// <exception cref="NotSupportedException">This container predates event store subscription contributions.</exception>
    IEventStoreSubscriptionContributions EventStoreSubscriptionContributions => throw new NotSupportedException("Event store subscription contributions are not supported by this service container.");
}
