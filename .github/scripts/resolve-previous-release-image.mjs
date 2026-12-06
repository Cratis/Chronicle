// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
import { setTimeout } from 'node:timers/promises';
import { pathToFileURL } from 'node:url';

const newestAttempts = 10;

function lookupError(imageTag) {
    const response = spawnSync('curl', [
        '--fail', '--silent', '--show-error', '--location', '--max-time', '60',
        `https://hub.docker.com/v2/repositories/cratis/chronicle/tags/${imageTag}`
    ], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'] });
    if (response.status !== 0) return `Previous release image cratis/chronicle:${imageTag} could not be resolved on Docker Hub.`;
    try {
        const metadata = JSON.parse(response.stdout);
        if (metadata.name === imageTag && Array.isArray(metadata.images) && metadata.images.length > 0) return null;
    } catch {
        // Invalid metadata is not evidence that an image has been published.
    }
    return `Docker Hub returned no image for cratis/chronicle:${imageTag}.`;
}

// Candidates are image tags ordered newest first. The newest is waited for within a bounded number of
// attempts, because a release's image is pushed to Docker Hub some minutes after the release is tagged.
// If it is still missing, the newest older candidate whose image is published is used instead, so a run
// that starts in that window still exercises an upgrade. Returns the resolved tag, or null when none resolves.
export async function resolvePreviousReleaseImage(candidates, delay = () => setTimeout(30000)) {
    const [newest, ...older] = candidates;
    let error;
    for (let attempt = 1; attempt <= newestAttempts; attempt++) {
        error = lookupError(newest);
        if (error === null) return newest;
        console.warn(`::warning::${error} (attempt ${attempt}/${newestAttempts})`);
        if (attempt < newestAttempts) await delay();
    }
    for (const candidate of older) {
        const olderError = lookupError(candidate);
        if (olderError === null) {
            console.warn(`::warning::Falling back to cratis/chronicle:${candidate} because cratis/chronicle:${newest} could not be resolved.`);
            return candidate;
        }
        console.warn(`::warning::${olderError}`);
    }
    console.error(`::error::No published previous release image resolved among ${candidates.length} candidate(s). ${error}`);
    return null;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
    const candidates = process.argv.slice(2);
    if (candidates.length === 0) {
        console.error('::error::No previous release image candidates were given.');
        process.exitCode = 1;
    } else {
        const resolved = await resolvePreviousReleaseImage(candidates);
        if (resolved === null) {
            process.exitCode = 1;
        } else {
            console.log(resolved);
        }
    }
}
