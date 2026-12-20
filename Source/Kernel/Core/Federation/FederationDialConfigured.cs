// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The kernel was told, at runtime, which local event store its dial link to the authority it enrolled with feeds, and whether it also serves its outbox.
/// </summary>
/// <remarks>
/// It is what <c language="text">Federation:Dial</c> would have said in configuration, for a kernel that was enrolled by redeeming a code and
/// has no such configuration. Configuration wins when it enables dialing.
/// </remarks>
/// <param name="EventStore">The local event store whose inbox receives the authority's events and whose outbox is served.</param>
/// <param name="Namespace">The local namespace.</param>
/// <param name="LogicalSource">The logical source name local consumer code refers to the authority by.</param>
/// <param name="Serve">Whether the kernel also serves its public outbox to the authority over the same connection.</param>
/// <param name="ServeEventTypes">The event types served. Empty serves every public event type.</param>
[EventType]
public record FederationDialConfigured(string EventStore, string Namespace, string LogicalSource, bool Serve, IEnumerable<string> ServeEventTypes);
