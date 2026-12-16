// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The result of attempting to lease a pending federation key.
/// </summary>
/// <param name="CanStage">Whether the slot is empty and the identity still matches.</param>
/// <param name="Pending">The state owned by the caller, if a key was acquired.</param>
[GenerateSerializer, Alias("Cratis.Chronicle.Federation.FederationPendingKeyAcquisition")]
public sealed record FederationPendingKeyAcquisition(
    [property: Id(0)] bool CanStage,
    [property: Id(1)] FederationPendingKeyState? Pending);
