// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// The scope a secret is stored in. When a name exists in several scopes the narrowest one wins when a request is built.
/// </summary>
public enum SecretStoreScope
{
    /// <summary>Visible to every event store and namespace of the kernel. Only an administrator can set or remove it.</summary>
    Global = 0,

    /// <summary>Visible to the event store and all of its namespaces.</summary>
    EventStore = 1,

    /// <summary>Visible to one namespace of the event store; the namespace of the event store the client uses.</summary>
    Namespace = 2
}
