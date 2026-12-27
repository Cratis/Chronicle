// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Integration.Clustering.for_Clustering;

/// <summary>Records a value protected by the subject's namespace-local key.</summary>
/// <param name="Value">The protected value.</param>
[EventType]
public record NamespaceProtectedValueAppended([property: PII] string Value);
