// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// The exception that is thrown when a replay is started on the read models of a rehearsal or branch.
/// </summary>
/// <param name="container">The <see cref="ReadModelContainerName"/> the replay was asked for.</param>
public class OverlayReplayNotSupported(ReadModelContainerName container)
    : Exception($"The read model '{container}' of a rehearsal or branch cannot be replayed like main's. A replay writes to a separate container, so the copies a rehearsal or branch keeps of its origin's instances would be lost.");
