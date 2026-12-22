// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Reports a Gone delivery for the lifecycle that was current when dispatch began.
/// </summary>
/// <param name="LifecycleId">The lifecycle captured before dispatch.</param>
/// <param name="Retirement">The safe diagnostic fact to retain.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.WebhookGoneDelivery")]
public record WebhookGoneDelivery([Id(0)] Guid LifecycleId, [Id(1)] WebhookRetirement Retirement);
