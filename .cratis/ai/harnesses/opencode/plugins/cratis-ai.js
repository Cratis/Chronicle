// cratis-ai-managed: harnesses/opencode/plugins/cratis-ai.js
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { realpathSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

// Delay importing the guard until the tool call. A missing corpus file must stop that call,
// not cause OpenCode to skip loading the plugin altogether.
function loadGuard() {
    const guard = join(dirname(realpathSync(fileURLToPath(import.meta.url))), '../hooks.mjs');
    return import(pathToFileURL(guard).href);
}

function logWarnings(warnings, log) {
    if (!warnings.length) return;
    // Logging a warning must neither delay nor fail an allowed command.
    void Promise.resolve().then(() => log(warnings.join('\n'))).catch(() => {});
}

const v1Writes = new Set(['edit', 'write', 'apply_patch']);
const v2Writes = new Set(['edit', 'write', 'patch']);

export default {
    id: 'cratis-ai',
    async setup(ctx) {
        await ctx.tool.hook('execute.before', async ({ tool, sessionID, input }) => {
            if (process.platform === 'win32' || (tool !== 'shell' && !v2Writes.has(tool))) return;
            const guards = await loadGuard();
            const request = { tool, sessionID, args: input, getSession: query => ctx.session.get(query) };
            const warnings = await (tool === 'shell' ? guards.opencodeV2ShellGuard : guards.opencodeWriteGuard)(request);
            logWarnings(warnings, message => console.warn(message));
        });
    },
    async server({ client, directory }) {
        return {
            'tool.execute.before': async ({ tool, sessionID }, { args }) => {
                if (process.platform === 'win32' || (tool !== 'bash' && !v1Writes.has(tool))) return;
                const guards = await loadGuard();
                const warnings = await (tool === 'bash' ? guards.opencodeGuard : guards.opencodeWriteGuard)({ tool, sessionID, args, directory });
                logWarnings(warnings, message => client.app.log({ body: { service: 'cratis-ai', level: 'warn', message } }));
            },
        };
    },
};
