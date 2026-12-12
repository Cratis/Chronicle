// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// The exception that is thrown when a replay is started on a read model of a rehearsal or branch that is not built from the event log.
/// </summary>
/// <param name="container">The <see cref="ReadModelContainerName"/> the replay was asked for.</param>
public class OverlayReplayNotSupported(ReadModelContainerName container)
    : Exception($"The read model '{container}' of a rehearsal or branch is not built from the event log only, so it cannot be replayed there. Only the event log of a rehearsal or branch holds everything it sees of its origin; its other event sequences start empty.");
