// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Defines a system that removes a namespace from an event store.
/// </summary>
public interface INamespaceRemover
{
    /// <summary>
    /// Remove a namespace: unsubscribe and remove its observers (and with them their reminders), drop the data
    /// stored for it and forget it. Removing a namespace that does not exist does nothing, and a removal that was
    /// interrupted can be repeated.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the namespace belongs to.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to remove.</param>
    /// <param name="expectedIncarnation">
    /// The optional incarnation the caller means to remove. When set, it is checked against the namespace lifecycle
    /// before the removal starts or resumes, and a different current incarnation refuses the removal.
    /// </param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NamespaceCannotBeRemoved">The namespace is the default namespace.</exception>
    /// <exception cref="NamespaceIncarnationUnavailable">An expected incarnation was given and the event store keeps no namespace lifecycles.</exception>
    Task Remove(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceIncarnationId? expectedIncarnation = default);

    /// <summary>
    /// Remove the rehearsal namespace, including storage prepared before it received any events.
    /// </summary>
    /// <param name="eventStore">The rehearsal's event store.</param>
    /// <param name="scope">The rehearsal scope.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support removing rehearsal namespaces.</exception>
    Task RemoveRehearsal(EventStoreName eventStore, BranchScope scope) => throw new NotSupportedException();
}
