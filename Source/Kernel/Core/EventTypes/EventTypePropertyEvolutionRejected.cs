// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Indicates a property cannot be added in place to an existing event generation.
/// </summary>
/// <param name="message">The reason the property cannot be added.</param>
/// <param name="property">The property name.</param>
/// <param name="path">The JSON Pointer to the property declaration.</param>
public abstract class EventTypePropertyEvolutionRejected(string message, string property, string path) : Exception(message)
{
    /// <summary>
    /// Gets the property name.
    /// </summary>
    public string Property { get; } = property;

    /// <summary>
    /// Gets the JSON Pointer to the property declaration.
    /// </summary>
    public string Path { get; } = path;
}
