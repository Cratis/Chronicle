// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;

namespace Cratis.Chronicle.Storage.Compliance;

/// <summary>
/// A linearizable fence read or verified sweep could not be obtained.
/// </summary>
/// <remarks>
/// This type itself means nothing was applied. A write that may have been applied throws <see cref="EncryptionKeyFenceWriteOutcomeUnknown"/>.
/// </remarks>
public class EncryptionKeyFenceUnavailable : Exception
{
    /// <summary>Initializes an unavailable fence for an identifier.</summary>
    /// <param name="identifier">The key identifier.</param>
    public EncryptionKeyFenceUnavailable(EncryptionKeyIdentifier identifier)
        : base(MessageFor(identifier))
    {
    }

    /// <summary>Initializes an unavailable fence from a failed read.</summary>
    /// <param name="cause">The failed fence read.</param>
    public EncryptionKeyFenceUnavailable(Exception cause)
        : base("The encryption key erasure fence could not be read; protected material cannot be used.", cause)
    {
    }

    /// <summary>Initializes an unavailable fence with a specific message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cause">The underlying failure.</param>
    protected EncryptionKeyFenceUnavailable(string message, Exception cause)
        : base(message, cause)
    {
    }

    /// <summary>
    /// Gets a value indicating whether the fence only failed to answer, so the same read can succeed later.
    /// </summary>
    /// <remarks>
    /// False unless the failure is known to be temporary. A damaged fence, a store without the required guarantees and an unknown
    /// write outcome never set it, because retrying cannot repair the first two and may repeat the last.
    /// </remarks>
    public bool IsTemporary { get; private init; }

    /// <summary>
    /// Creates the exception for a fence whose store did not answer.
    /// </summary>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="cause">The timeout, lost connection or other temporary failure.</param>
    /// <returns>An exception with <see cref="IsTemporary"/> set.</returns>
    public static EncryptionKeyFenceUnavailable Temporarily(EncryptionKeyIdentifier identifier, Exception cause) =>
        new(MessageFor(identifier), cause) { IsTemporary = true };

    /// <summary>
    /// Creates the exception for composed stores that could not report their fences.
    /// </summary>
    /// <param name="failures">The failure of each store.</param>
    /// <returns>An exception that is temporary only when every failure is.</returns>
    public static EncryptionKeyFenceUnavailable FromFailures(IReadOnlyCollection<Exception> failures) =>
        new(new AggregateException(failures)) { IsTemporary = AreTemporary(failures) };

    /// <summary>
    /// Decide whether every failure is a store that is only temporarily unavailable.
    /// </summary>
    /// <param name="failures">The failures.</param>
    /// <returns><see langword="true"/> if there are failures and all of them are temporary.</returns>
    internal static bool AreTemporary(IReadOnlyCollection<Exception> failures) =>
        failures.Count > 0 && failures.All(_ => _ is EncryptionKeyFenceUnavailable { IsTemporary: true } or EncryptionKeyStoreNotResponding);

    static string MessageFor(EncryptionKeyIdentifier identifier) =>
        $"A linearizable encryption key fence for identifier '{identifier}' is unavailable.";
}
