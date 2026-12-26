// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents what a peer may read from this event store's outbox.
/// </summary>
/// <remarks>
/// A grant covers either all public event types or a specific set. The ceiling is always the public event types,
/// so no grant, however broad, exposes a private or unspecified event type.
/// <para>
/// A grant can further be limited to events addressed to certain audiences, and can allow event types that carry protected
/// personal data to cross. Both are off by default.
/// </para>
/// </remarks>
/// <param name="AllPublic">Whether the grant covers every public event type.</param>
/// <param name="EventTypes">The specific event types granted when <paramref name="AllPublic"/> is false.</param>
/// <param name="Audiences">The audiences the grant is limited to. Empty or absent means the grant is not limited by audience.</param>
/// <param name="ProtectedEventTypes">The event types that may carry protected values over the link. Empty or absent means none.</param>
public record FederationGrant(
    bool AllPublic,
    IReadOnlySet<EventTypeId> EventTypes,
    IReadOnlyList<string>? Audiences = null,
    IReadOnlySet<EventTypeId>? ProtectedEventTypes = null)
{
    /// <summary>
    /// The name of the named tag that addresses an event to an audience.
    /// </summary>
    public const string AudienceTagName = "audience";

    /// <summary>
    /// Gets a grant covering every public event type.
    /// </summary>
    public static FederationGrant AllPublicEventTypes { get; } = new(true, new HashSet<EventTypeId>());

    /// <summary>
    /// Gets a value indicating whether the grant is limited to certain audiences.
    /// </summary>
    public bool IsRestrictedToAudiences => Audiences is { Count: > 0 };

    /// <summary>
    /// Create a grant for specific event types.
    /// </summary>
    /// <param name="eventTypes">The event types to grant.</param>
    /// <returns>The grant.</returns>
    public static FederationGrant For(params EventTypeId[] eventTypes) => new(false, new HashSet<EventTypeId>(eventTypes));

    /// <summary>
    /// Check whether an event type may be delivered to the peer.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <param name="visibility">The visibility of the event type.</param>
    /// <returns>True when the event type is public and covered by the grant.</returns>
    public bool Permits(EventTypeId eventType, EventTypeVisibility visibility) =>
        visibility == EventTypeVisibility.Public && (AllPublic || EventTypes.Contains(eventType));

    /// <summary>
    /// Check whether an event addressed to certain audiences may be delivered to the peer.
    /// </summary>
    /// <param name="namedTags">The named tags of the event.</param>
    /// <returns>True when the grant is not limited by audience, or the event is addressed to one of its audiences.</returns>
    /// <remarks>
    /// An event without an audience never crosses a grant that is limited to audiences.
    /// </remarks>
    public bool PermitsAudience(IEnumerable<NamedTag> namedTags) =>
        !IsRestrictedToAudiences ||
        namedTags.Any(tag =>
            string.Equals(tag.Name.Value, AudienceTagName, StringComparison.Ordinal) &&
            Audiences!.Contains(tag.Value, StringComparer.Ordinal));

    /// <summary>
    /// Check whether events of an event type may carry protected values over the link.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <returns>True when the grant lists the event type as one that may carry protected values.</returns>
    public bool PermitsProtected(EventTypeId eventType) => ProtectedEventTypes?.Contains(eventType) == true;
}
