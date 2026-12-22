// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Chooses the event type schema a kernel can receive.
/// </summary>
internal static class EventTypeSchemas
{
    /// <summary>
    /// Gets what is known about a connected kernel's support for precise event type schemas.
    /// </summary>
    /// <param name="connection">The connection to the kernel.</param>
    /// <returns>The known support.</returns>
    internal static PreciseEventTypeSchemaSupport GetPreciseEventTypeSchemaSupport(this IChronicleConnection connection)
    {
        if (connection is not IKernelCapabilities capabilities)
        {
            return PreciseEventTypeSchemaSupport.Unknown;
        }

        // Read on both sides of the capabilities, so a check answering in between is never taken for a kernel without support.
        var knownBefore = capabilities.CapabilitiesAreKnown;
        if (capabilities.Capabilities.Contains(KernelCapabilities.PreciseEventTypeSchemas))
        {
            return PreciseEventTypeSchemaSupport.Supported;
        }

        return knownBefore && capabilities.CapabilitiesAreKnown
            ? PreciseEventTypeSchemaSupport.Unsupported
            : PreciseEventTypeSchemaSupport.Unknown;
    }

    /// <summary>
    /// Generates the schema to register for an event type.
    /// </summary>
    /// <param name="generator">The schema generator.</param>
    /// <param name="type">The event type.</param>
    /// <param name="eventTypes">The registry the event type belongs to.</param>
    /// <param name="support">What is known about the kernel's support for precise schemas.</param>
    /// <returns>The schema to register.</returns>
    /// <remarks>
    /// The legacy shape has no protection metadata, so it is only used unchanged for a kernel known to need it.
    /// While the support is unknown, protected properties are described precisely and all others keep the legacy shape.
    /// </remarks>
    internal static JsonSchema GenerateEventTypeSchema(this IJsonSchemaGenerator generator, Type type, IEventTypes eventTypes, PreciseEventTypeSchemaSupport support) => support switch
    {
        PreciseEventTypeSchemaSupport.Supported => generator.Generate(type, eventTypes),
        PreciseEventTypeSchemaSupport.Unsupported => generator.GenerateLegacyEventType(type, eventTypes),
        _ => generator.GenerateLegacyEventType(type, eventTypes).RestoringProtectedProperties(generator.Generate(type, eventTypes))
    };
}
