// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Represents the rules a namespace name must follow.
/// </summary>
public static class NamespaceNameRules
{
    /// <summary>
    /// The message used when a namespace name contains a comma.
    /// </summary>
    public const string CommaMessage = "The namespace name must not contain a comma. A name like 'a,a' usually means the tenant header was sent twice.";

    /// <summary>
    /// The message used when a namespace name contains the separator of rehearsal and branch suffixes.
    /// </summary>
    public const string BranchSeparatorMessage = "The namespace name must not contain '~'. It separates a namespace from its rehearsals and branches in physical names.";

    /// <summary>
    /// Gets whether a namespace name contains a comma.
    /// </summary>
    /// <param name="name">The namespace name.</param>
    /// <returns>True if it contains a comma; false otherwise.</returns>
    public static bool ContainsComma(string name) => name.Contains(',');

    /// <summary>
    /// Gets whether a namespace name contains the separator that joins a physical name and a rehearsal or branch suffix.
    /// </summary>
    /// <param name="name">The namespace name.</param>
    /// <returns>True if it contains the separator; false otherwise.</returns>
    /// <remarks>
    /// A namespace named <c language="text">a~staging</c> would have the same event store database as the rehearsal
    /// <c language="text">Staging</c> of namespace <c language="text">a</c>, so new namespaces cannot hold it.
    /// </remarks>
    public static bool ContainsBranchSeparator(string name) => name.Contains(BranchSuffix.Separator);

    /// <summary>Gets whether a name uses the branch separator only as part of a valid scope.</summary>
    /// <param name="name">The name to check for implicit use.</param>
    /// <returns>True for unscoped names and valid scopes.</returns>
    public static bool IsAdmissibleImplicitName(string name) => !ContainsBranchSeparator(name) || BranchScope.TryParse(name, out _);

    /// <summary>Refuses an invalid scope unless it is an existing legacy namespace.</summary>
    /// <param name="name">The namespace to address.</param>
    /// <param name="store">The event store whose durable listing is checked.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidNamespaceName">The name has a reserved separator and is not listed.</exception>
    internal static async Task RequireImplicitName(EventStoreNamespaceName name, IEventStoreStorage store)
    {
        if (!IsAdmissibleImplicitName(name.Value) && !await store.Namespaces.IsListed(name))
        {
            throw new InvalidNamespaceName(BranchSeparatorMessage);
        }
    }
}
