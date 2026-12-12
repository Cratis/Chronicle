// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>The namespace is absent or never had a lifecycle.</summary>
/// <param name="eventStore">The event store.</param>
/// <param name="namespace">The namespace.</param>
public class NamespaceLifecycleNotFound(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    : NamespaceIncarnationUnavailable($"Namespace '{@namespace}' in event store '{eventStore}' has no lifecycle.");
