// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Knows which append errors mean nothing was written and the same append can succeed later.
/// </summary>
internal static class RetryableAppendErrors
{
    /// <summary>
    /// Checks whether an error is retryable.
    /// </summary>
    /// <param name="error">The <see cref="AppendError"/> to check.</param>
    /// <returns><see langword="true"/> if the unchanged append can be retried.</returns>
    internal static bool Contains(AppendError error) =>
        error == AppendError.ConstraintIndexUnavailable ||
        error == AppendError.SequenceNumberCollisionsPersisted ||
        error == AppendError.EventSourceIsBeingMerged ||
        error == AppendError.EncryptionKeyFenceUnavailable;
}
