// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Namespace incarnation coordination is disabled or unsupported by the provider.</summary>
public class NamespaceIncarnationUnavailable : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NamespaceIncarnationUnavailable"/> class.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    public NamespaceIncarnationUnavailable(EventStoreName eventStore)
        : base($"Namespace incarnation coordination is unavailable for event store '{eventStore}'.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NamespaceIncarnationUnavailable"/> class for a more specific cause.
    /// </summary>
    /// <param name="message">The message.</param>
    protected NamespaceIncarnationUnavailable(string message)
        : base(message)
    {
    }
}
