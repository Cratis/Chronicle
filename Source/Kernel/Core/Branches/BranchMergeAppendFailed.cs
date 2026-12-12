// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when the origin refuses events being merged into it.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/> that was merged.</param>
/// <param name="eventSequenceId">The <see cref="EventSequenceId"/> appended to.</param>
/// <param name="result">The <see cref="IdempotentAppendManyResult"/> the origin returned.</param>
/// <remarks>
/// Events merged before the refusal stay in the origin and the rehearsal or branch stays open; merging again appends only
/// what is missing.
/// </remarks>
public class BranchMergeAppendFailed(BranchScope scope, EventSequenceId eventSequenceId, IdempotentAppendManyResult result)
    : Exception($"Merging '{scope}' into '{eventSequenceId}' was refused: " +
        $"{result.Result.ConcurrencyViolations.Count()} concurrency violations, {result.Result.ConstraintViolations.Count()} constraint violations, " +
        $"{result.Result.Errors.Count()} errors, {result.Conflicts.Count()} idempotency conflicts. Merge again once resolved; events already merged are not appended twice.");
