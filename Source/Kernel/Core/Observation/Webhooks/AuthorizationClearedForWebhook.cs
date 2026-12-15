// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Represents the event for the authorization of a webhook being cleared, so that it has no authorization.
/// </summary>
[EventType, AllEventStores]
public record AuthorizationClearedForWebhook();
