// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Records a partition a catch-up step stopped reading before it finished.
/// </summary>
/// <param name="Partition">The partition the step read.</param>
/// <param name="LastHandledEventSequenceNumber">The last event the step handled, or unavailable when it handled none.</param>
/// <param name="StartEventSequenceNumber">The first position the step was to read.</param>
public record IncompletePartition(Key Partition, EventSequenceNumber LastHandledEventSequenceNumber, EventSequenceNumber StartEventSequenceNumber);
