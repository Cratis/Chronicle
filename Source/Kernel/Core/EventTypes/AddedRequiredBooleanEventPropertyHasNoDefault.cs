// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// A required boolean schema declaration cannot be added without a default.
/// </summary>
/// <param name="eventTypeId">The identifier of the event type.</param>
/// <param name="property">The property name.</param>
/// <param name="path">The JSON Pointer to the property declaration.</param>
public class AddedRequiredBooleanEventPropertyHasNoDefault(string eventTypeId, string property, string path)
    : EventTypePropertyEvolutionRejected($"Event type '{eventTypeId}' property '{property}' has a required boolean schema with no default. Give it a default or add a new generation.", property, path);
