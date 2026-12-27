// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Declares a former identifier of a reactor or reducer for rename diagnostics. Does not move its position.
/// </summary>
/// <param name="id">The former observer identifier.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class FormerlyKnownAsAttribute(string id) : Attribute
{
    /// <summary>
    /// Gets the former observer identifier.
    /// </summary>
    public ObserverId Id { get; } = id;
}
