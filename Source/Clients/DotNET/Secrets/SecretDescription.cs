// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Describes a stored secret. It never carries the value: the kernel does not return one.
/// </summary>
/// <param name="Name">The name of the secret.</param>
/// <param name="Scope">The <see cref="SecretStoreScope"/> the secret is stored in.</param>
/// <param name="Namespace">The namespace of a namespace secret; empty otherwise.</param>
/// <param name="Modified">When the secret was last set.</param>
public record SecretDescription(string Name, SecretStoreScope Scope, string Namespace, DateTimeOffset Modified);
