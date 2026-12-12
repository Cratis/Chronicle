// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Optional provider capability for loading and sizing a synthetic namespace.</summary>
internal interface IShapeLoadHost
{
    /// <summary>Creates an indexed event sequence for the namespace.</summary>
    /// <param name="namespace">The catalog namespace.</param>
    /// <param name="eventTypes">The catalog schema storage.</param>
    /// <returns>The load target.</returns>
    ShapeTarget CreateShapeSequence(string @namespace, IEventTypesStorage eventTypes);

    /// <summary>Measures the data and indexes for the loaded target.</summary>
    /// <param name="target">The load target.</param>
    /// <returns>The measured size and its source.</returns>
    Task<ShapeStorageSize> MeasureSize(ShapeTarget target);
}
