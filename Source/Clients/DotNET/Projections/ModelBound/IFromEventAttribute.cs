// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.ModelBound;

/// <summary>
/// Defines an attribute that indicates that a read model or property is populated from an event.
/// </summary>
public interface IFromEventAttribute : IEventBoundAttribute, IKeyedAttribute
{
    /// <summary>
    /// Gets the optional name of the property on the event that identifies the parent read model instance.
    /// </summary>
    string? ParentKey { get; }

    /// <summary>
    /// Gets a constant value to use as the key. All events of this type will update the same read model instance.
    /// </summary>
    string? ConstantKey { get; }

    /// <summary>
    /// Gets whether to discard the event if the root read model does not exist or is not initialized.
    /// </summary>
    bool UpdateOnly => false;
}
