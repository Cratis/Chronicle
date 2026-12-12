// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
    public static bool ContainsBranchSeparator(string name) => name.Contains(Concepts.Branches.BranchSuffix.Separator);
}
