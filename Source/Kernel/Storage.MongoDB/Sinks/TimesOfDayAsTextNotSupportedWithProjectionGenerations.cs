// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// The exception that is thrown when times of day are to be stored as text while projection generations are enabled.
/// </summary>
/// <param name="readModel">The identifier of the read model.</param>
public class TimesOfDayAsTextNotSupportedWithProjectionGenerations(ReadModelIdentifier readModel)
    : CannotKeepTimesOfDayAsText($"Read model '{readModel}' keeps times of day as text, which cannot be combined with projection generations (features.projectionGenerations). Turn one of them off.");
