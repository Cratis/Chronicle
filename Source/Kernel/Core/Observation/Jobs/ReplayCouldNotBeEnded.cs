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
    // A later replay finds these in the message stored with the failed job, so every reason for a promotion that is or may be
    // unconfirmed starts with one of them.
    const string PromotionNotConfirmedPrefix = "Chronicle could not confirm that the read model rebuilt by ";
    const string EarlierReplaysNotReadPrefix = "The replay did not succeed, and Chronicle could not read whether an earlier one ";

    /// <summary>
    /// Checks whether a failed replay job was failed because the outcome of a promotion is not known, its own or possibly an earlier one's.
    /// </summary>
    /// <param name="messages">The exception messages stored with the job.</param>
    /// <returns>True if it was.</returns>
    internal static bool IsPromotionNotConfirmed(IEnumerable<string> messages) =>
        messages.Any(message =>
            message.StartsWith(PromotionNotConfirmedPrefix, StringComparison.Ordinal) ||
            message.StartsWith(EarlierReplaysNotReadPrefix, StringComparison.Ordinal));

    /// <summary>
    /// Creates the exception for a promotion that was started, and whose outcome is not known.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded PromotionNotConfirmed(Exception? innerException) =>
        new($"{PromotionNotConfirmedPrefix}the replay was put in place.", innerException);

    /// <summary>
    /// Creates the exception for a replay that put nothing in place, after an earlier one whose promotion was not confirmed.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay, if there was one.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded EarlierPromotionNotConfirmed(Exception? innerException) =>
        new($"{PromotionNotConfirmedPrefix}an earlier replay was put in place, and this replay did not succeed either.", innerException);

    /// <summary>
    /// Creates the exception for a replay that put nothing in place, when it is not known whether an earlier one may have.
    /// </summary>
    /// <param name="innerException">The failure to read the earlier replays.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded EarlierReplaysNotRead(Exception? innerException) =>
        new($"{EarlierReplaysNotReadPrefix}may have put its read model in place.", innerException);

    /// <summary>
    /// Creates the exception for a replay that a silo could not leave.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded NotEndedOnEverySilo(Exception? innerException) =>
        new("The replay could not be ended on every silo, and the read model it rebuilt was not put in place.", innerException);
}
