// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// What a hosted federation subject may do in one direction: the target it addresses and the event types allowed.
/// </summary>
/// <remarks>
/// The target is decided by the operator, never by the certificate or the request. The ceiling is always the set of public event
/// types: no entry, however broad, exposes a private or unspecified event type.
/// </remarks>
/// <param name="Direction">The direction the entry governs.</param>
/// <param name="EventStore">The event store the subject's link addresses.</param>
/// <param name="Namespace">The namespace of that event store the subject's link addresses.</param>
/// <param name="AllPublic">Whether the entry covers every public event type.</param>
/// <param name="EventTypes">The specific event types allowed when <paramref name="AllPublic"/> is false.</param>
/// <param name="Audiences">The audiences the entry is limited to: only events whose <c language="text">audience</c> named tag is one of them cross. Empty or absent means the entry is not limited by audience.</param>
/// <param name="ProtectedEventTypes">The event types that may carry protected personal data over the link. The producer releases the protected values and the consumer protects them again under its own key for the same subject. Empty or absent means none.</param>
public record FederationPolicyEntry(
    FederationDirection Direction,
    string EventStore,
    string Namespace,
    bool AllPublic,
    IReadOnlyList<string> EventTypes,
    IReadOnlyList<string>? Audiences = null,
    IReadOnlyList<string>? ProtectedEventTypes = null);
