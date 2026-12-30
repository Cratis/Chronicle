// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// The exception that is thrown when a secret an operation declares is not stored in any scope the event store can see.
/// </summary>
/// <param name="name">The name of the secret. The name is not itself secret; the value is never part of an error.</param>
public class SecretNotFound(string name)
    : Exception($"The secret '{name}' is not stored. Set it for the event store, or globally, before it is used.")
{
    /// <summary>
    /// Gets the name of the secret that was not found.
    /// </summary>
    public string Name { get; } = name;
}
