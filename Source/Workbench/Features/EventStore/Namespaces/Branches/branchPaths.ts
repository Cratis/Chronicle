// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { BranchStatus } from 'Features/Concepts/Branches';
import { BranchInformation } from 'Features/Branches';
import { readModelsPath } from '../ReadModels/readModelsPath';

/**
 * Tells whether a rehearsal or branch still holds events and read models to browse. Merging, discarding or purging
 * ends it and deletes what it stored.
 * @param branch The {@link BranchInformation}.
 * @returns True if it can be browsed.
 */
export const isBrowsable = (branch: BranchInformation): boolean =>
    !!branch.namespace && (branch.status === BranchStatus.active || branch.status === BranchStatus.expiring || branch.status === BranchStatus.expired);

/**
 * Builds the router path of the Sequences page working in a rehearsal or branch.
 * @param eventStore The event store.
 * @param branch The {@link BranchInformation}, whose namespace addresses the rehearsal or branch.
 * @returns The path, or undefined when there is nothing left to browse.
 */
export const branchEventsPath = (eventStore: string, branch: BranchInformation): string | undefined =>
    eventStore && isBrowsable(branch)
        ? `/event-store/${encodeURIComponent(eventStore)}/${encodeURIComponent(branch.namespace)}/sequences`
        : undefined;

/**
 * Builds the router path of the Read Models page working in a rehearsal or branch, which shows its read models over
 * those of its origin.
 * @param eventStore The event store.
 * @param branch The {@link BranchInformation}, whose namespace addresses the rehearsal or branch.
 * @returns The path, or undefined when there is nothing left to browse.
 */
export const branchReadModelsPath = (eventStore: string, branch: BranchInformation): string | undefined =>
    eventStore && isBrowsable(branch)
        ? readModelsPath(encodeURIComponent(eventStore), encodeURIComponent(branch.namespace))
        : undefined;
