// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.Reducers.Clients;

/// <summary>
/// Defines a system that is capable of comparing <see cref="ReducerDefinition">reducer definitions</see>.
/// </summary>
public interface IReducerDefinitionComparer
{
    /// <summary>
    /// Compare the stored <see cref="ReducerDefinition"/> with the incoming one, without any storage access.
    /// </summary>
    /// <param name="stored">The stored <see cref="ReducerDefinition"/>, or null when none is stored.</param>
    /// <param name="incoming">The incoming <see cref="ReducerDefinition"/>.</param>
    /// <returns>The <see cref="ReducerDefinitionCompareResult"/>.</returns>
    ReducerDefinitionCompareResult Compare(ReducerDefinition? stored, ReducerDefinition incoming);
}
