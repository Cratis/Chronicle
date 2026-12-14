// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// The result of cancelling a scheduled append.
/// </summary>
/// <param name="Status">The outcome.</param>
[GenerateSerializer]
public record CancelScheduledAppendResult([property: Id(0)] CancelScheduledAppendStatus Status);
