// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors;

/// <summary>
/// Defines a system that is capable of comparing <see cref="ReactorDefinition">reactor definitions</see>.
/// </summary>
public interface IReactorDefinitionComparer
{
    /// <summary>
    /// Compare the stored <see cref="ReactorDefinition"/> with the incoming one, without any storage access.
    /// </summary>
    /// <param name="stored">The stored <see cref="ReactorDefinition"/>, or null when none is stored.</param>
    /// <param name="incoming">The incoming <see cref="ReactorDefinition"/>.</param>
    /// <returns>The <see cref="ReactorDefinitionCompareResult"/>.</returns>
    ReactorDefinitionCompareResult Compare(ReactorDefinition? stored, ReactorDefinition incoming);
}
