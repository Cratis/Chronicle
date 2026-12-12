// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Compliance.GDPR;

/// <summary>
/// The exception that is thrown when a subject's encryption key is erased, or a new one authorized, in a rehearsal or branch.
/// </summary>
/// <remarks>
/// A rehearsal or branch protects its values with the keys of the namespace it belongs to (see
/// <see cref="BranchScope.KeysNamespaceOf"/>), so erasing a key there would erase it for production as well, and erasure
/// cannot be undone. It is refused instead; the subject is erased in the namespace, which reaches the rehearsals and branches too.
/// </remarks>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/> of the rehearsal or branch.</param>
public class SubjectKeysAreManagedInTheNamespace(EventStoreNamespaceName @namespace)
    : Exception($"'{@namespace}' is a rehearsal or branch, which shares the encryption keys of namespace '{BranchScope.KeysNamespaceOf(@namespace)}'. Erase a subject, or allow it a new key, in that namespace; it reaches every rehearsal and branch of it.");
