// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// Describes a declared rename consistently in diagnostics and registration failures.
/// </summary>
internal static class DeclaredRenameDescription
{
    /// <summary>
    /// Formats the former observer's progress and the new observer's independent start policy.
    /// </summary>
    /// <param name="rename">The declared rename details.</param>
    /// <returns>The diagnostic description.</returns>
    internal static string Format(DeclaredRename rename)
    {
        var progress = rename.Progress is { } recorded
            ? string.Create(CultureInfo.InvariantCulture, $"Recorded next position: {recorded.NextEventSequenceNumber.Value}, tail: {TailOf(recorded)}, approximate handled count: {recorded.HandledEventCount}, running state: {recorded.RunningState}.")
            : "No recorded progress in this namespace.";
        var start = rename.StartPolicy == ObserverStartPolicy.AfterTail
            ? "The new observer starts after the tail observed at initial positioning; it skips existing events, including any history the former observer had not handled."
            : "The new observer catches up from the sequence start (from the fork point on an event-log branch).";
        return $"Former sequence '{rename.EventSequenceId}': {progress} Former subscription: {rename.Subscription}. {start}";
    }

    static string TailOf(FormerObserverProgress progress) => progress.TailEventSequenceNumber.IsActualValue
        ? progress.TailEventSequenceNumber.Value.ToString(CultureInfo.InvariantCulture)
        : "not recorded";
}
