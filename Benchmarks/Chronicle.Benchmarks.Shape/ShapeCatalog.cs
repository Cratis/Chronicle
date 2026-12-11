// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Cratis.Chronicle.Contracts.Events;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The shared definitions generated once per profile and reused in every namespace.
/// </summary>
public sealed class ShapeCatalog
{
    ShapeCatalog(ShapeProfile profile)
    {
        Profile = profile;
        Namespaces = [.. Enumerable.Range(0, profile.Namespaces).Select(index => string.Create(CultureInfo.InvariantCulture, $"namespace-{index:D2}"))];
        EventTypes = ShapeCatalogDefinitions.EventTypes(profile);
        EventSourceTypes = ShapeCatalogDefinitions.EventSourceTypes(profile, EventTypes);
        ReadModels = ShapeCatalogDefinitions.ReadModels(profile);

        var subscriptions = new ShapeSubscriptions(profile, EventSourceTypes);
        Projections = subscriptions.Projections();
        Reducers = subscriptions.Reducers();
        Reactors = subscriptions.Reactors();
        Constraints = subscriptions.Constraints();
        Digest = ShapeDigest.Of(this);
    }

    /// <summary>
    /// Gets the profile that defines this catalog.
    /// </summary>
    public ShapeProfile Profile { get; }

    /// <summary>
    /// Gets the namespace names in generation order.
    /// </summary>
    public ImmutableArray<string> Namespaces { get; }

    /// <summary>
    /// Gets the event types in generation order.
    /// </summary>
    public ImmutableArray<ShapeEventType> EventTypes { get; }

    /// <summary>
    /// Gets the event source types in generation order.
    /// </summary>
    public ImmutableArray<ShapeEventSourceType> EventSourceTypes { get; }

    /// <summary>
    /// Gets the read models in generation order.
    /// </summary>
    public ImmutableArray<ShapeReadModel> ReadModels { get; }

    /// <summary>
    /// Gets the projections in generation order.
    /// </summary>
    public ImmutableArray<ShapeProjection> Projections { get; }

    /// <summary>
    /// Gets the reducers in generation order.
    /// </summary>
    public ImmutableArray<ShapeReducer> Reducers { get; }

    /// <summary>
    /// Gets the reactors in generation order.
    /// </summary>
    public ImmutableArray<ShapeReactor> Reactors { get; }

    /// <summary>
    /// Gets the constraints in generation order.
    /// </summary>
    public ImmutableArray<ShapeConstraint> Constraints { get; }

    /// <summary>
    /// Gets the number of observers in one namespace.
    /// </summary>
    public int ObserversPerNamespace => Projections.Length + Reducers.Length + Reactors.Length;

    /// <summary>
    /// Gets the total number of observers in all namespaces.
    /// </summary>
    public int TotalObservers => ObserversPerNamespace * Namespaces.Length;

    /// <summary>
    /// Gets the SHA-256 digest of the canonical catalog definitions.
    /// </summary>
    public string Digest { get; }

    /// <summary>
    /// Generates the definitions from the profile's catalog seed.
    /// </summary>
    /// <param name="profile">The workload profile.</param>
    /// <returns>The immutable catalog.</returns>
    public static ShapeCatalog Generate(ShapeProfile profile) => new(profile);

    /// <summary>
    /// Creates one registration per event type in catalog order.
    /// </summary>
    /// <param name="eventStore">The name to include in the registration.</param>
    /// <returns>The event type registrations.</returns>
    public IEnumerable<EventTypeRegistration> EventTypeRegistrations(string eventStore) =>
        EventTypes.Select(eventType => eventType.ToRegistration(eventStore));
}
