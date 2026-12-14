// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Represents the refusal of an append because a schedule it carries cannot be replaced right now: the earlier schedule of the same key is being delivered.
/// </summary>
/// <param name="Keys">The keys of the schedules being delivered.</param>
public record SchedulesDelivering(IReadOnlyList<string> Keys);
