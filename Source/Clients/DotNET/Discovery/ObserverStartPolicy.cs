// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// How the new observer chooses its initial position, independently of the former observer.
/// </summary>
public enum ObserverStartPolicy
{
    /// <summary>
    /// Starts with the sequence's history, or at the fork point in an event-log branch.
    /// </summary>
    FromSequenceStart = 0,

    /// <summary>
    /// Starts after the tail observed at initial positioning.
    /// </summary>
    AfterTail = 1,
}
