// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// The acknowledged outcome of one namespace removal checkpoint.
/// </summary>
public enum NamespaceRemovalStageOutcome
{
    /// <summary>The checkpoint's effect is acknowledged; removal moves on to the next checkpoint.</summary>
    Completed = 0,

    /// <summary>
    /// The checkpoint is waiting for work outside the owner's turn, such as grains deactivating. The owner never blocks
    /// on it: a later wake issues the checkpoint again until it completes or the attempt's deadline passes.
    /// </summary>
    Waiting = 1,

    /// <summary>Grains or data of the namespace are still present, so removal returns to deactivating its grains.</summary>
    RequiresDeactivation = 2
}
