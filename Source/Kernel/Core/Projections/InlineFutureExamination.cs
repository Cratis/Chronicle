// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents the result of examining a future that holds its content.
/// </summary>
/// <param name="Outcome">What is known about the event.</param>
/// <param name="Reference">The reference that can replace the content, when the event is verified.</param>
/// <param name="Reason">The reason to park with, when the outcome decides it.</param>
internal sealed record InlineFutureExamination(InlineFutureOutcome Outcome, ProjectionFuture? Reference = null, ParkReason? Reason = null);
