// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Holds the limits and progress of one re-admission call.
/// </summary>
/// <param name="current">The event sequence the projection reads now.</param>
/// <param name="limit">The number of futures that may become pending.</param>
/// <param name="maxExaminations">The number of futures whose event may be read.</param>
/// <param name="examinations">The examinations of the call.</param>
internal sealed class Readmission(EventSequenceId current, int limit, int maxExaminations, InlineFutureExaminations examinations)
{
    int _remainingExaminations = maxExaminations;

    /// <summary>Gets the event sequence the projection reads now.</summary>
    internal EventSequenceId Current { get; } = current;

    /// <summary>Gets the examinations of the call.</summary>
    internal InlineFutureExaminations Examinations { get; } = examinations;

    /// <summary>Gets the futures that can become pending and are not written yet.</summary>
    internal List<ProjectionFuture> Admitted { get; } = [];

    /// <summary>Gets the number of futures that became pending.</summary>
    internal int Readmitted { get; private set; }

    /// <summary>Gets the number of futures that were checked and did not become pending.</summary>
    internal int Skipped { get; set; }

    /// <summary>Gets or sets a value indicating whether storage has to be read again.</summary>
    internal bool IsUncertain { get; set; }

    /// <summary>Gets a value indicating whether no more futures may become pending.</summary>
    internal bool IsFull => Readmitted + Admitted.Count >= limit;

    /// <summary>Takes one of the event reads the call may do.</summary>
    /// <returns>True when there was one left and the call may still examine futures; otherwise false.</returns>
    internal bool TryTakeExamination() => Examinations.CanContinue && _remainingExaminations-- > 0;

    /// <summary>Records how many of the admitted futures became pending.</summary>
    /// <param name="moved">The number of futures that became pending.</param>
    internal void Complete(int moved)
    {
        Readmitted += moved;
        Skipped += Admitted.Count - moved;
        Admitted.Clear();
    }
}
