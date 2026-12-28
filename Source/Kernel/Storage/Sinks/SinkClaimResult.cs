// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The result of a write requested with a claim.
/// </summary>
/// <param name="WriteResult">The sink's write outcome.</param>
/// <param name="Outcome">The outcome of recording the claim.</param>
public sealed record SinkClaimResult(SinkWriteResult WriteResult, SinkClaimOutcome Outcome);
