// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events;

internal static partial class EventGenerationReleaseLogging
{
    [LoggerMessage(LogLevel.Warning, "Delivery is held at event type '{EventType}', sequence number {SequenceNumber}, because the encryption key could not be read. Causes: {Causes}")]
    internal static partial void DeliveryHeldByKeyStore(this ILogger<EventGenerationRelease> logger, EventTypeId eventType, EventSequenceNumber sequenceNumber, string causes);
}
