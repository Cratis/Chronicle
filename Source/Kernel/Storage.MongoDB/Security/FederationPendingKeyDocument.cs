// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Storage.MongoDB.Security;

/// <summary>
/// The single pending federation key document.
/// </summary>
/// <param name="Id">The slot identifier.</param>
/// <param name="State">The pending key state.</param>
internal sealed record FederationPendingKeyDocument(string Id, FederationPendingKeyState State);
