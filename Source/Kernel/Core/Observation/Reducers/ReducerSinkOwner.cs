// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers;

/// <summary>
/// Provides the name a reducer writes to an <see cref="ISink"/> under.
/// </summary>
internal static class ReducerSinkOwner
{
    /// <summary>
    /// Gets the owner a sink knows the writes of a reducer by.
    /// </summary>
    /// <param name="reducerId">The <see cref="ReducerId"/> of the reducer.</param>
    /// <returns>The owner, which is the same for everything that works on the reducer's sink.</returns>
    internal static ProjectionId AsSinkOwner(this ReducerId reducerId) => new(reducerId.Value);
}
