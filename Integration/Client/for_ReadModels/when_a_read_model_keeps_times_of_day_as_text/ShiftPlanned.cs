// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text;

[EventType]
public record ShiftPlanned(TimeOnly Start);
