// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents where a secret lives: its scope, and its name inside it.
/// </summary>
/// <param name="EventStore">The event store; empty for a global secret.</param>
/// <param name="Namespace">The namespace; empty for a global or an event store secret.</param>
/// <param name="Name">The name of the secret.</param>
public partial record SecretAddress(string EventStore, string Namespace, string Name)
{
    /// <summary>
    /// The longest name a secret can have.
    /// </summary>
    public const int MaxNameLength = 200;

    /// <summary>
    /// Gets the <see cref="SecretScope"/> of the address.
    /// </summary>
    public SecretScope Scope
    {
        get
        {
            if (EventStore.Length == 0) return SecretScope.Global;
            return Namespace.Length == 0 ? SecretScope.EventStore : SecretScope.Namespace;
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9_.\-@:]{1,200}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NamePattern { get; }

    /// <summary>
    /// Gets the address of a global secret.
    /// </summary>
    /// <param name="name">The name of the secret.</param>
    /// <returns>The <see cref="SecretAddress"/>.</returns>
    public static SecretAddress Global(string name) => new(string.Empty, string.Empty, name);

    /// <summary>
    /// Gets the address of an event store secret.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="name">The name of the secret.</param>
    /// <returns>The <see cref="SecretAddress"/>.</returns>
    public static SecretAddress ForEventStore(string eventStore, string name) => new(eventStore, string.Empty, name);

    /// <summary>
    /// Gets the address of a namespace secret.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="name">The name of the secret.</param>
    /// <returns>The <see cref="SecretAddress"/>.</returns>
    public static SecretAddress ForNamespace(string eventStore, string @namespace, string name) => new(eventStore, @namespace, name);

    /// <summary>
    /// Gets whether a text is a valid name of a secret: letters, digits and <c language="csharp">- _ . @ :</c>, up to <see cref="MaxNameLength"/> characters.
    /// </summary>
    /// <param name="name">The name to check.</param>
    /// <returns>True when the name can be stored.</returns>
    public static bool IsValidName(string? name) => !string.IsNullOrEmpty(name) && NamePattern.IsMatch(name);
}
