// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers;

/// <summary>
/// Represents the outcome of replacing the stored read model of a partition with a rebuilt one.
/// </summary>
/// <param name="Result">What the sink did.</param>
/// <param name="Notification">The change to notify watchers of, or null when nothing was stored or nothing is watching.</param>
public record ReducerReplaceOutcome(IsolatedReplaceResult Result, ReadModelChangeNotification? Notification);
