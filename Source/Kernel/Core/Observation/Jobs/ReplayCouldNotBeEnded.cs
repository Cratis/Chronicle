// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// The exception that fails a replay job whose replay could not be ended safely, so the observer is kept replaying.
/// </summary>
/// <remarks>
/// The failed job is what tells an operator that the replay did not end, and what the observer's watchdog spaces out the
/// next replays by. A failed job is never resumed; only a new replay ends the hold.
/// </remarks>
/// <param name="reason">Why the replay could not be ended.</param>
/// <param name="innerException">The last failure to end it.</param>
internal sealed class ReplayCouldNotBeEnded(string reason, Exception? innerException)
    : Exception($"{reason} The observer handles no live events until a new replay ends. Chronicle starts one by itself; to start it sooner, replay the observer.", innerException)
{
    /// <summary>
    /// Creates the exception for a promotion that was started, and whose outcome is not known.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded PromotionNotConfirmed(Exception? innerException) =>
        new("Chronicle could not confirm that the read model rebuilt by the replay was put in place.", innerException);

    /// <summary>
    /// Creates the exception for a replay that a silo could not leave.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded NotEndedOnEverySilo(Exception? innerException) =>
        new("The replay could not be ended on every silo, and the read model it rebuilt was not put in place.", innerException);
}
