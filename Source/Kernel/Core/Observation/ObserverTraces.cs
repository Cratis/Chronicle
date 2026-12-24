// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Traces;

namespace Cratis.Chronicle.Observation;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ObserverTraces
{
    [Span("cratis.chronicle.observer.handle", ActivityKind.Internal)]
    internal static partial IActivityScope<Observer> Handle(this IActivitySource<Observer> source);

    [Span("cratis.chronicle.observer.deliver_page", ActivityKind.Internal)]
    internal static partial IActivityScope<Observer> DeliverPage(this IActivitySource<Observer> source);
}
