// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Branches;

/// <summary>
/// The exception that is thrown when a storage provider does not provide the branch catalog.
/// </summary>
public class BranchCatalogStorageNotSupported() : Exception("The storage provider does not support rehearsals and branches.");
