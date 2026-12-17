// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_updating_only_existing_rows;

[EventType]
public record PaymentRecorded(string InvoiceId, int Amount, string? PaymentMethodId = null);
