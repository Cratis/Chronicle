// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;

/// <summary>
/// The exception that is thrown when the schema of an event type has a number that MongoDB can not store without losing digits.
/// </summary>
/// <param name="eventTypeId">The event type being registered.</param>
/// <param name="generation">The generation the schema is for.</param>
/// <param name="path">The JSON path of the number in the schema.</param>
public class EventTypeSchemaNumberNotSupported(EventTypeId eventTypeId, EventTypeGeneration generation, string path)
    : Exception($"Event type '{eventTypeId}' at generation {generation} has a number at '{path}' in its schema that MongoDB can not store exactly. At most {StoredSchemaJson.SupportedDigits} significant digits are supported.");
