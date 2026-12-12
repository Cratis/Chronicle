// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a namespace name carries the branch separator but addresses no valid rehearsal or branch.
/// </summary>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
public class InvalidBranchScope(EventStoreNamespaceName @namespace)
    : Exception($"'{@namespace}' does not address a rehearsal or a branch. A rehearsal is addressed as '{{namespace}}~{{rehearsal}}' and a branch as '{{namespace}}~{{main or rehearsal}}~{{branch}}'.");
