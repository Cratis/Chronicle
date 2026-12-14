// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces;

/// <summary>The removal has no outstanding recovery attempt that can be reconciled.</summary>
public class NamespaceRemovalNotReconcilable() : Exception("The namespace removal has no outstanding Cleanup, Drop or DeleteListing to reconcile.");
