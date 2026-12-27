// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// The MongoDB sink could not establish that it can keep times of day as text.
/// </summary>
/// <param name="reason">The reason, without any raw driver diagnostics.</param>
internal sealed class TimesOfDayAsTextRefused(string reason) : CannotKeepTimesOfDayAsText(reason);
