// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Compliance.GDPR;

/// <summary>
/// The exception that is thrown when a namespace cannot be resolved for an erasure or lifecycle authorization.
/// </summary>
/// <param name="eventStore">The event store.</param>
/// <param name="namespace">The namespace that could not be resolved.</param>
public sealed class ErasureNamespaceUnresolved(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    : Exception($"Namespace '{@namespace}' could not be resolved in event store '{eventStore}'.");
