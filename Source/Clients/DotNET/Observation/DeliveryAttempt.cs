// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Work to deliver an observation, optionally with a way to answer without running the handler.
/// </summary>
/// <param name="Work">The work to run.</param>
/// <param name="Reject">The response to rejection, or null for work that cannot be rejected.</param>
/// <param name="StaleAt">The deadline for starting the work, if it can be rejected.</param>
internal sealed record DeliveryAttempt(Func<Task> Work, Func<DeliveryRejection, Task>? Reject, DateTimeOffset? StaleAt);
