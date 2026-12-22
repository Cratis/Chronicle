// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// An added property needs a default to supply its value in historical events.
/// </summary>
public class AddedEventPropertyRequiresDefault : EventTypePropertyEvolutionRejected
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AddedEventPropertyRequiresDefault"/> class.
    /// </summary>
    /// <param name="eventTypeId">The identifier of the event type.</param>
    /// <param name="property">The property name.</param>
    /// <param name="path">The JSON Pointer to the property declaration.</param>
    public AddedEventPropertyRequiresDefault(string eventTypeId, string property, string path)
        : this(eventTypeId, property, path, false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AddedEventPropertyRequiresDefault"/> class.
    /// </summary>
    /// <param name="eventTypeId">The identifier of the event type.</param>
    /// <param name="property">The property name.</param>
    /// <param name="path">The JSON Pointer to the property declaration.</param>
    /// <param name="isProtected">Whether the property is protected and therefore cannot carry a default.</param>
    internal AddedEventPropertyRequiresDefault(string eventTypeId, string property, string path, bool isProtected)
        : base(CreateMessage(eventTypeId, property, isProtected), property, path)
    {
    }

    static string CreateMessage(string eventTypeId, string property, bool isProtected) => isProtected
        ? $"Event type '{eventTypeId}' property '{property}' requires a default, but is protected and cannot be added with a default. Add a new generation."
        : $"Event type '{eventTypeId}' property '{property}' requires a default. Give it a default or add a new generation.";
}
