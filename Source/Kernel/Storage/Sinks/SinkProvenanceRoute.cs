// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Distinguishes successive bindings of a logical route and retires each when its provider releases it.
/// </summary>
/// <param name="Key">The provider-specific route.</param>
/// <param name="Lifetime">Signals that this binding no longer has access to its storage.</param>
/// <param name="ReleaseStarted">Checks whether admission closed before the retirement callback ran.</param>
internal sealed record SinkProvenanceRoute(object Key, CancellationToken Lifetime, Func<bool>? ReleaseStarted);
