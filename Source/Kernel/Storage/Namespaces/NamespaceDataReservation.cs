// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Namespaces;

/// <summary>A provider-verified physical location above a namespace's previously reserved generations.</summary>
/// <param name="StorageName">The physical location to persist.</param>
/// <param name="Generation">The generation allocated to the location.</param>
public sealed record NamespaceDataReservation(string StorageName, long Generation);
