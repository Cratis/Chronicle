// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>An observer snapshot and its revision from the same read.</summary>
/// <param name="State">The snapshot.</param>
/// <param name="Revision">The revision of the snapshot.</param>
public record VersionedObserverState(ObserverState State, ObserverStateRevision Revision);
