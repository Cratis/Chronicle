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
/// Represents an implementation of <see cref="IServices"/>.
/// </summary>
/// <param name="Compliance"><see cref="ICompliance"/> instance.</param>
/// <param name="EventStores"><see cref="IEventStores"/> instance.</param>
/// <param name="Namespaces"><see cref="INamespaces"/> instance.</param>
/// <param name="Recommendations"><see cref="IRecommendations"/> instance.</param>
/// <param name="Patterns"><see cref="IPatterns"/> instance.</param>
/// <param name="Identities"><see cref="IIdentities"/> instance.</param>
/// <param name="Sequences"><see cref="Sequences.IEventSequences"/> instance.</param>
/// <param name="EventTypes"><see cref="IEventTypes"/> instance.</param>
/// <param name="Constraints"><see cref="IConstraints"/> instance.</param>
/// <param name="Observers"><see cref="IObservers"/> instance.</param>
/// <param name="FailedPartitions"><see cref="IFailedPartitions"/> instance.</param>
/// <param name="Reactors"><see cref="IReactors"/> instance.</param>
/// <param name="Reducers"><see cref="IReducers"/> instance.</param>
/// <param name="Projections"><see cref="IProjections"/> instance.</param>
/// <param name="Webhooks"><see cref="IWebhooks"/> instance.</param>
/// <param name="ExternalServices"><see cref="IExternalServices"/> instance.</param>
/// <param name="Captures"><see cref="ICaptures"/> instance.</param>
/// <param name="EventStoreSubscriptions"><see cref="IEventStoreSubscriptions"/> instance.</param>
/// <param name="ReadModels"><see cref="IReadModels"/> instance.</param>
/// <param name="MaterializedReadModels"><see cref="IMaterializedReadModels"/> instance.</param>
/// <param name="ReadModelExplorer"><see cref="ReadModelExplorer.IReadModelExplorer"/> instance.</param>
/// <param name="Jobs"><see cref="IJobs"/> instance.</param>
/// <param name="Seeding"><see cref="IEventSeeding"/> instance.</param>
/// <param name="Users"><see cref="IUsers"/> instance.</param>
/// <param name="Applications"><see cref="IApplications"/> instance.</param>
/// <param name="Server"><see cref="IServer"/> instance.</param>
/// <param name="Connections"><see cref="IConnectionService"/> instance.</param>
/// <param name="EventSources"><see cref="IEventSources"/> instance.</param>
public sealed record Services(
    ICompliance Compliance,
    IEventStores EventStores,
    INamespaces Namespaces,
    IRecommendations Recommendations,
    IPatterns Patterns,
    IIdentities Identities,
    Sequences.IEventSequences Sequences,
    IEventTypes EventTypes,
    IConstraints Constraints,
    IObservers Observers,
    IFailedPartitions FailedPartitions,
    IReactors Reactors,
    IReducers Reducers,
    IProjections Projections,
    IWebhooks Webhooks,
    IExternalServices ExternalServices,
    ICaptures Captures,
    IEventStoreSubscriptions EventStoreSubscriptions,
    IReadModels ReadModels,
    IMaterializedReadModels MaterializedReadModels,
    ReadModelExplorer.IReadModelExplorer ReadModelExplorer,
    IJobs Jobs,
    IEventSeeding Seeding,
    IUsers Users,
    IApplications Applications,
    IServer Server,
    IConnectionService Connections,
    IEventSources EventSources) : IServices
{
    Security.IAdministrators? _administrators;
    Events.Constraints.Operator.IConstraintIndexes? _constraintIndexes;
    Occurrences.IOccurrences? _occurrences;
    Imports.IImports? _imports;
    Branches.IBranches? _branches;
    Secrets.ISecrets? _secrets;
    Observation.Multiplexed.IMultiplexedObservation? _multiplexedObservation;
    global::Cratis.Chronicle.Contracts.Federation.IFederation? _federation;
    IEventStoreSubscriptionContributions? _eventStoreSubscriptionContributions;

    /// <inheritdoc/>
    public Security.IAdministrators Administrators
    {
        get => _administrators ?? throw new NotSupportedException("Administrators are not supported by this service container.");
        init => _administrators = value;
    }

    /// <inheritdoc/>
    public Secrets.ISecrets Secrets
    {
        get => _secrets ?? throw new NotSupportedException("Secrets are not supported by this service container.");
        init => _secrets = value;
    }

    /// <inheritdoc/>
    public Events.Constraints.Operator.IConstraintIndexes ConstraintIndexes
    {
        get => _constraintIndexes ?? throw new NotSupportedException("Constraint indexes are not supported by this service container.");
        init => _constraintIndexes = value;
    }

    /// <inheritdoc/>
    public Observation.Multiplexed.IMultiplexedObservation MultiplexedObservation
    {
        get => _multiplexedObservation ?? throw new NotSupportedException("Multiplexed observation is not supported by this service container.");
        init => _multiplexedObservation = value;
    }

    /// <inheritdoc/>
    public Occurrences.IOccurrences Occurrences
    {
        get => _occurrences ?? throw new NotSupportedException("Occurrences are not supported by this service container.");
        init => _occurrences = value;
    }

    /// <inheritdoc/>
    public global::Cratis.Chronicle.Contracts.Federation.IFederation Federation
    {
        get => _federation ?? throw new NotSupportedException("Federation is not supported by this service container.");
        init => _federation = value;
    }

    /// <inheritdoc/>
    public IEventStoreSubscriptionContributions EventStoreSubscriptionContributions
    {
        get => _eventStoreSubscriptionContributions ?? throw new NotSupportedException("Event store subscription contributions are not supported by this service container.");
        init => _eventStoreSubscriptionContributions = value;
    }

    /// <summary>
    /// Gets the import sessions service.
    /// </summary>
    /// <exception cref="NotSupportedException">The service container does not provide imports.</exception>
    public Imports.IImports Imports
    {
        get => _imports ?? throw new NotSupportedException("Imports are not supported by this service container.");
        init => _imports = value;
    }

    /// <summary>
    /// Gets the rehearsals and branches service.
    /// </summary>
    /// <exception cref="NotSupportedException">The service container does not provide rehearsals and branches.</exception>
    public Branches.IBranches Branches
    {
        get => _branches ?? throw new NotSupportedException("Rehearsals and branches are not supported by this service container.");
        init => _branches = value;
    }
}
