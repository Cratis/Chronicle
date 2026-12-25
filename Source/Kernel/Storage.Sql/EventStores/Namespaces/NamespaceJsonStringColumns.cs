// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;

/// <summary>
/// Pairs (entity type, property name) for columns whose value is a pre-serialized JSON string
/// stored in a provider-native JSON column. Used by <see cref="NamespaceDbContext.OnModelCreating"/>
/// to ensure EF Core sends the parameter with the matching provider type — only PostgreSQL
/// requires the explicit binding because its <c language="csharp">jsonb</c> type does not accept implicit casts
/// from <c language="csharp">text</c>. This is a temporary workaround until <c language="csharp">JsonColumn&lt;string&gt;</c> in
/// <c language="csharp">Cratis.Arc.EntityFrameworkCore</c> registers the entity column mapping automatically.
/// </summary>
internal static class NamespaceJsonStringColumns
{
    /// <summary>
    /// The (entity type, property name) pairs to bind to the provider-native JSON column type.
    /// </summary>
    public static readonly (Type EntityType, string PropertyName)[] All =
    [
        (typeof(Observers.ObserverDefinitionChangeEntry), nameof(Observers.ObserverDefinitionChangeEntry.Data)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.PartitionClaims)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.ObserverWideClaim)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.TypeSetControl)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.Initialization)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.WebhookProbe)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.WebhookRetirement)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.DurableSubscription)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.DeliveryFences)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.InFlightPartitions)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.HeldBackDeliveries)),
        (typeof(Observers.ObserverState), nameof(Observers.ObserverState.PartitionRepairs)),
        (typeof(FailedPartitions.FailedPartition), "StateJson"),
        (typeof(Recommendations.Recommendation), "RequestJson"),
        (typeof(Patterns.BehaviorPattern), "FacetsJson"),
        (typeof(Projections.ProjectionFutureEntity), "EventContentJson"),
        (typeof(Projections.ProjectionFutureEntity), "ParentKeyJson"),
        (typeof(Changesets.Changeset), "ChangesetData"),
        (typeof(Seeding.EventSeedsEntity), "ByEventTypeJson"),
        (typeof(Seeding.EventSeedsEntity), "ByEventSourceJson"),
        (typeof(Imports.ImportEntity), nameof(Imports.ImportEntity.Payload)),
        (typeof(Imports.ImportChunkEntity), nameof(Imports.ImportChunkEntity.Payload)),
    ];
}
