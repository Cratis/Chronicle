// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events;

public partial class EventTypes
{
    /// <summary>
    /// The event types already warned about, by connection. Registries for different namespaces share a connection, and each registers the same types again.
    /// </summary>
    static readonly ConditionalWeakTable<IChronicleConnection, ConcurrentDictionary<(EventStoreName EventStore, EventType EventType, PreciseEventTypeSchemaSupport Support), bool>> _warnedByConnection = [];
    ILogger<EventTypes>? _logger;

    /// <summary>
    /// Supplies the logger used for warnings about registered schemas.
    /// </summary>
    /// <param name="logger">The logger.</param>
    internal void UseLogger(ILogger<EventTypes> logger) => _logger = logger;

    void WarnAboutProtectedLegacyProperties(IChronicleConnection connection, PreciseEventTypeSchemaSupport support)
    {
        if (_logger is null || support == PreciseEventTypeSchemaSupport.Supported) return;

        var warned = _warnedByConnection.GetValue(connection, _ => new());
        foreach (var (eventType, clrType) in _typesByEventType)
        {
            if (warned.ContainsKey((_eventStoreName, eventType, support))) continue;

            var properties = _jsonSchemaGenerator.GenerateLegacyEventType(clrType, this)
                .UnprotectedPropertyPaths(_jsonSchemaGenerator.Generate(clrType, this))
                .ToArray();
            if (!warned.TryAdd((_eventStoreName, eventType, support), true) || properties.Length == 0) continue;

            var paths = string.Join(", ", properties);
            if (support == PreciseEventTypeSchemaSupport.Unsupported)
            {
                _logger.ProtectionNotSupportedByKernel(eventType.Id, eventType.Generation, _eventStoreName, paths);
            }
            else
            {
                _logger.ProtectedPropertiesSentWithoutKnownSupport(eventType.Id, eventType.Generation, _eventStoreName, paths);
            }
        }
    }
}
