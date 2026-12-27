// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// The exception that is thrown when read models in a registration cannot keep their times of day as text.
/// </summary>
/// <param name="refusals">The refusal of each read model.</param>
public class ReadModelsCannotKeepTimesOfDayAsText(IEnumerable<CannotKeepTimesOfDayAsText> refusals)
    : CannotKeepTimesOfDayAsText(string.Join(Environment.NewLine, refusals.Select(_ => _.Message)));
