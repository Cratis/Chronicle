// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// The exception that is thrown when a namespace cannot be created because its name is not allowed.
/// </summary>
public class InvalidNamespaceName : Exception
{
    /// <summary>Initializes a new instance of the <see cref="InvalidNamespaceName"/> class for a name containing a comma.</summary>
    /// <param name="eventStore">The event store the namespace was meant for.</param>
    /// <param name="namespace">The namespace that was refused.</param>
    public InvalidNamespaceName(EventStoreName eventStore, EventStoreNamespaceName @namespace)
        : base($"The namespace name '{@namespace}' is not allowed in event store '{eventStore}' because it contains a comma. A name like 'a,a' usually means the tenant header was sent twice.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="InvalidNamespaceName"/> class from a name rule.</summary>
    /// <param name="reason">The reason the name was refused.</param>
    internal InvalidNamespaceName(string reason) : base(reason)
    {
    }
}
