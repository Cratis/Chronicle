// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// A default cannot be recorded for an added protected property.
/// </summary>
/// <param name="eventTypeId">The identifier of the event type.</param>
/// <param name="property">The property name.</param>
/// <param name="path">The JSON Pointer to the property declaration.</param>
public class AddedProtectedEventPropertyHasDefault(string eventTypeId, string property, string path)
    : EventTypePropertyEvolutionRejected($"Event type '{eventTypeId}' property '{property}' is protected and cannot be added with a default. Add a new generation.", property, path);
