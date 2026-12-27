// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Defines what a sink knows about whether a container it was asked about exists.
/// </summary>
public enum ContainerPresence
{
    /// <summary>
    /// The sink can not tell. The container has to be treated as one that may exist.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// The container exists, and removing it from the sink would remove data.
    /// </summary>
    Present = 1,

    /// <summary>
    /// There is no such container.
    /// </summary>
    Missing = 2
}
