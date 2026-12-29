// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// The exception that fails a replay job whose replay could not be ended safely, so the observer is kept replaying.
/// </summary>
/// <remarks>
/// The failed job is what tells an operator that the replay did not end, and what the observer's watchdog spaces out the
/// next replays by. A failed job is never resumed; only a new replay ends the hold, and when a promotion is not confirmed, only one that succeeds.
/// </remarks>
/// <param name="reason">Why the replay could not be ended.</param>
/// <param name="heldUntil">What releases the observer.</param>
/// <param name="innerException">The last failure to end it.</param>
#pragma warning disable CA1064 // Only stored with a failed job and never caught outside of the kernel
internal sealed class ReplayCouldNotBeEnded(string reason, string heldUntil, Exception? innerException)
    : Exception($"{reason} The observer handles no live events until {heldUntil}. Chronicle starts one by itself; to start it sooner, replay the observer.", innerException)
{
    /// <summary>
    /// A later replay finds this in the message stored with the failed job, so every reason for a promotion that is or may be unconfirmed starts with it.
    /// </summary>
    const string PromotionNotConfirmedPrefix = "Chronicle could not confirm that the read model rebuilt by ";
    const string AReplaySucceeds = "a new replay succeeds";

    /// <summary>
    /// Checks whether a failed replay job was failed because the outcome of a promotion is not known, its own or possibly an earlier one's.
    /// </summary>
    /// <param name="messages">The exception messages stored with the job.</param>
    /// <returns>True if it was.</returns>
    internal static bool IsPromotionNotConfirmed(IEnumerable<string> messages) =>
        messages.Any(message => message.StartsWith(PromotionNotConfirmedPrefix, StringComparison.Ordinal));

    /// <summary>
    /// Creates the exception for a promotion that was started, and whose outcome is not known.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded PromotionNotConfirmed(Exception? innerException) =>
        new($"{PromotionNotConfirmedPrefix}the replay was put in place.", AReplaySucceeds, innerException);

    /// <summary>
    /// Creates the exception for a replay that put nothing in place, after an earlier one whose promotion was not confirmed.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay, if there was one.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded EarlierPromotionNotConfirmed(Exception? innerException) =>
        new($"{PromotionNotConfirmedPrefix}an earlier replay was put in place, and this replay did not succeed either.", AReplaySucceeds, innerException);

    /// <summary>
    /// Creates the exception for a replay that put nothing in place, when it is not known whether an earlier one may have.
    /// </summary>
    /// <param name="innerException">The failure to read the earlier replays.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded EarlierReplaysNotRead(Exception? innerException) =>
        new($"{PromotionNotConfirmedPrefix}an earlier replay was not put in place, because it could not read how the earlier replays ended. This replay did not succeed.", AReplaySucceeds, innerException);

    /// <summary>
    /// Creates the exception for a replay that a silo could not leave.
    /// </summary>
    /// <param name="innerException">The last failure to end the replay.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded NotEndedOnEverySilo(Exception? innerException) =>
        new("The replay could not be ended on every silo, and the read model it rebuilt was not put in place.", "a new replay ends", innerException);

    /// <summary>
    /// Creates the exception for a replay that stopped before it had read too many of its partitions.
    /// </summary>
    /// <param name="count">The number of partitions it did not finish.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded TooManyIncompletePartitions(int count) =>
        new($"The replay stopped before it finished {count} event sources, which is too many to continue one by one.", "a new replay ends", null);

    /// <summary>
    /// Creates the exception for a replay that stopped early while a server in the cluster can not continue its partitions.
    /// </summary>
    /// <param name="count">The number of partitions it did not finish.</param>
    /// <returns>The exception.</returns>
    internal static ReplayCouldNotBeEnded EarlierReleaseCanNotContinue(int count) =>
        new($"The replay stopped before it finished {count} event sources, and a server of an earlier release can not continue them.", "a new replay ends", null);
}
