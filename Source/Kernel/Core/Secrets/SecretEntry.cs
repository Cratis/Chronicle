// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents what is known about a stored secret. It never holds the value.
/// </summary>
/// <param name="Address">The <see cref="SecretAddress"/> of the secret.</param>
/// <param name="Modified">When the secret was last set.</param>
public record SecretEntry(SecretAddress Address, DateTimeOffset Modified);
