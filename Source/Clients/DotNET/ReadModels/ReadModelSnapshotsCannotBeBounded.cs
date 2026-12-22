// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>Thrown when bounded snapshots are not supported.</summary>
/// <param name="readModelType">The read model type.</param>
/// <param name="reason">The reason bounded snapshots are not supported.</param>
public class ReadModelSnapshotsCannotBeBounded(Type readModelType, string reason)
    : Exception($"Snapshots for read model '{readModelType.FullName}' cannot be bounded: {reason}.");
