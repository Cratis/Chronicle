// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

/// <summary>
/// Holds times in every shape a read model can. A concept is declared as the type it wraps, the way a client registers its schema.
/// </summary>
public record TypeWithNestedTimes(
    TimeOnly Time,
    TimeOnly? NullableTime,
    IEnumerable<TimeOnly> Times,
    TimeOnly Concept,
    TypeWithTimes Nested,
    IEnumerable<TypeWithTimes> Children);
