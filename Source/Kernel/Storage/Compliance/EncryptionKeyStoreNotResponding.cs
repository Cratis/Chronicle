// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;

namespace Cratis.Chronicle.Storage.Compliance;

/// <summary>
/// The exception that is thrown when a key store did not answer a read, so the same read can succeed later.
/// </summary>
/// <remarks>
/// Deliberately not an <see cref="EncryptionKeyFenceUnavailable"/>. A release that is not strict turns that exception into an empty
/// value, which a reducer or projection could save over the real one. This failure has to stay visible.
/// </remarks>
/// <param name="identifier">The <see cref="EncryptionKeyIdentifier"/> that was being read.</param>
/// <param name="cause">The timeout, lost connection or other temporary failure.</param>
public class EncryptionKeyStoreNotResponding(EncryptionKeyIdentifier identifier, Exception cause)
    : Exception($"The encryption key store did not answer for identifier '{identifier}'.", cause);
