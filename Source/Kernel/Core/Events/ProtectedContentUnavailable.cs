// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events;

/// <summary>
/// The exception that is thrown when protected content cannot be released because the encryption key store cannot answer.
/// </summary>
/// <remarks>It carries no inner exception, subject or content, so it can safely be recorded on a failed partition and logged.</remarks>
/// <param name="eventType">The <see cref="EventTypeId"/> of the held event.</param>
/// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> of the held event.</param>
public class ProtectedContentUnavailable(EventTypeId eventType, EventSequenceNumber sequenceNumber)
    : Exception($"Protected content of event type '{eventType}' at sequence number '{sequenceNumber}' is unavailable because the encryption key store could not answer. Delivery resumes when the key can be read again.")
{
    /// <summary>
    /// Decide whether a failure was caused by the encryption key store not being able to answer.
    /// </summary>
    /// <param name="exception">The failure, searched through its inner and aggregated exceptions.</param>
    /// <returns>True when the key store could not answer.</returns>
    internal static bool IsCausedByKeyStore(Exception? exception) => exception switch
    {
        null => false,
        EncryptionKeyFenceUnavailable or EncryptionKeyStorageUnavailable or EncryptionKeyStoreNotResponding => true,
        AggregateException aggregate => aggregate.InnerExceptions.Any(IsCausedByKeyStore),
        _ => IsCausedByKeyStore(exception.InnerException)
    };
}
