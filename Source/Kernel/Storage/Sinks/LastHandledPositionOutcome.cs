// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The outcome of asking a sink for the position of the last event a read model instance has handled.
/// </summary>
public enum LastHandledPositionOutcome
{
    /// <summary>The sink cannot tell, whether or not there is an instance.</summary>
    Unknown = 0,

    /// <summary>There is no instance for the key.</summary>
    NoRow = 1,

    /// <summary>The instance holds the position of the last event it has handled.</summary>
    Position = 2
}
