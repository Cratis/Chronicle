// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events;

internal static partial class EventTypesLogMessages
{
    [LoggerMessage(LogLevel.Warning, "The kernel does not support precise event type schemas, so event type '{EventType}' generation {Generation} in event store '{EventStore}' is registered without the protection declared for {Properties}. Values in these properties can be stored unprotected. Upgrade the kernel to a version that supports precise event type schemas")]
    internal static partial void ProtectionNotSupportedByKernel(this ILogger<EventTypes> logger, EventTypeId eventType, EventTypeGeneration generation, EventStoreName eventStore, string properties);

    [LoggerMessage(LogLevel.Information, "The kernel's capabilities are unknown, so event type '{EventType}' generation {Generation} in event store '{EventStore}' is registered with the protection declared for {Properties}. If the kernel refuses the registration because the schema changed, upgrade the kernel, or do not skip the compatibility check")]
    internal static partial void ProtectedPropertiesSentWithoutKnownSupport(this ILogger<EventTypes> logger, EventTypeId eventType, EventTypeGeneration generation, EventStoreName eventStore, string properties);
}
