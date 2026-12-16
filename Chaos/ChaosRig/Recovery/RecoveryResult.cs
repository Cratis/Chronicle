// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>The outcome of one bounded recovery case.</summary>
/// <param name="Status">Only recovered means the case passed.</param>
/// <param name="Reason">The recovery or failure evidence summarized for the caller.</param>
/// <param name="SiloDeclaredDead">For reconnect, whether either silo was actually declared dead; null means unverified.</param>
internal sealed record RecoveryResult(RecoveryStatus Status, string Reason, bool? SiloDeclaredDead = null);
