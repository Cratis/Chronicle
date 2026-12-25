// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

/// <summary>
/// Holds times in every shape a read model can.
/// </summary>
/// <param name="Time">A single time.</param>
/// <param name="NullableTime">A time that can be missing.</param>
/// <param name="Times">A list of times.</param>
/// <param name="Concept">A concept, declared as the type it wraps, the way a client registers its schema.</param>
/// <param name="Nested">Times in a nested object.</param>
/// <param name="Children">Times in a list of children.</param>
public record TypeWithNestedTimes(
    TimeOnly Time,
    TimeOnly? NullableTime,
    IEnumerable<TimeOnly> Times,
    TimeOnly Concept,
    TypeWithTimes Nested,
    IEnumerable<TypeWithTimes> Children);
