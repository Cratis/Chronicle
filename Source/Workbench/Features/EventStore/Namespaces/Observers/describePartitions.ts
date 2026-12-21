// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import strings from 'Strings';

const partitionStrings = strings.eventStore.namespaces.observers.details.partitions;

/** The partitions of one set as a short line: the listed keys, then how many more exist beyond the list; "None" when empty. */
export const describePartitions = (listed: string[] | undefined, total: number | undefined): string => {
    const keys = listed ?? [];
    const count = total ?? keys.length;
    if (count === 0) return partitionStrings.none;

    const more = count - keys.length;
    const line = keys.join(', ');
    if (more <= 0) return line;
    const moreText = partitionStrings.more.replace('{count}', more.toString());
    return line.length === 0 ? moreText : `${line}, ${moreText}`;
};
