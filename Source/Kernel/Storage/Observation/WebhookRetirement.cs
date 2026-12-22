// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// The retained fact that a webhook receiver was permanently gone.
/// </summary>
/// <param name="Authority">The diagnostic authority, without credentials or resource identifiers.</param>
/// <param name="Occurred">When the receiver reported HTTP 410.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.Observation.WebhookRetirement")]
public record WebhookRetirement([Id(0)] string Authority, [Id(1)] DateTimeOffset Occurred);
