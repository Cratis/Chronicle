// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

public record TypeWithTimes(TimeOnly Time, TimeOnly? NullableTime, IEnumerable<TimeOnly> Times);
