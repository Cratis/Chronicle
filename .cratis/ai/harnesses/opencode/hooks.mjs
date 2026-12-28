// cratis-ai-managed: harnesses/opencode/hooks.mjs
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { statSync } from 'node:fs';
import { homedir } from 'node:os';
import { dirname, isAbsolute, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { patchTargets, runShellGuards, runWriteGuard } from '../../hooks/scripts/cratis-shell-guards.mjs';

const scripts = resolve(dirname(fileURLToPath(import.meta.url)), '../../hooks/scripts');
const guardOptions = { scriptsDirectory: scripts, executable: 'bash', timeoutMs: 10_000, totalBudgetMs: 20_000 };
// OpenCode V2 reads `name:` as a machine or workspace only before a rooted path; `docs:notes.md` is a local file name.
const localPrefix = /^local:(?=\/|~|\\|[a-z]:[\\/])/i;
const environmentPrefix = /^[a-z][\w.+-]+:(?:\/|~|\\|[a-z]:[\\/])/i;

function validatePath(value) {
    if (typeof value !== 'string' || !value.trim() || /[\0\r\n]/.test(value)) {
        throw new Error('Malformed OpenCode path.');
    }
    return value;
}

function localPath(value) {
    validatePath(value);
    const path = value.replace(localPrefix, '');
    if (environmentPrefix.test(path)) throw new Error('Cratis guards cannot check paths on another machine or workspace.');
    if (path === '~') return homedir();
    if (path.startsWith('~/')) return resolve(homedir(), `.${path.slice(1)}`);
    return path;
}

function requireDirectory(directory) {
    if (typeof directory === 'string' && isAbsolute(directory) && statSync(directory, { throwIfNoEntry: false })?.isDirectory()) {
        return directory;
    }
    throw new Error('The OpenCode working directory does not exist locally.');
}

async function sessionDirectory(sessionID, getSession) {
    let session;
    try {
        session = await getSession({ sessionID });
    } catch {
        throw new Error('Cratis guards could not look up the OpenCode session directory.');
    }
    return requireDirectory(session?.location?.directory);
}

export async function opencodeV2ShellGuard({ sessionID, args, getSession }) {
    const workdir = args?.workdir === undefined || args.workdir === '' ? undefined : localPath(args.workdir);
    const directory = workdir && isAbsolute(workdir)
        ? workdir
        : resolve(await sessionDirectory(sessionID, getSession), workdir ?? '.');
    return opencodeGuard({ sessionID, args: { command: args?.command }, directory: requireDirectory(directory) });
}

export async function opencodeWriteGuard({ sessionID, tool, args, directory, getSession }) {
    const paths = tool === 'apply_patch' || tool === 'patch'
        ? (typeof args?.patchText === 'string' ? patchTargets(args.patchText) : [])
        : [getSession ? args?.path : args?.filePath];
    if (!paths.length) throw new Error('OpenCode patch has no file header.');
    const targets = paths.map(getSession ? localPath : validatePath);
    const cwd = getSession ? await sessionDirectory(sessionID, getSession) : requireDirectory(directory);
    const { denied, context } = await runWriteGuard({
        cwd, hook_event_name: 'PreToolUse', session_id: sessionID || 'opencode',
    }, targets, guardOptions);
    if (denied !== undefined) throw new Error(denied);
    return context;
}

function normalizeShellPayload(sessionID, args, directory) {
    const { command, workdir } = args ?? {};
    if (typeof command !== 'string' || !command.trim() || command.includes('\0')) return;
    if (workdir !== undefined && typeof workdir !== 'string') return;
    // OpenCode resolves a relative workdir against the instance directory.
    const cwd = workdir ? resolve(directory, workdir) : directory;
    if (!statSync(cwd).isDirectory()) return;
    return {
        hook_event_name: 'PreToolUse', tool_name: 'Bash', tool_input: { command }, cwd,
        session_id: sessionID || 'opencode',
    };
}

/**
 * Returns guard warnings, or throws the denial: a rejected `tool.execute.before` hook is what stops the tool.
 * Options are for isolated tests; the plugin uses the managed scripts and deadlines.
 */
export async function opencodeGuard({ sessionID, args, directory }, options = {}) {
    let result;
    try {
        const canonical = normalizeShellPayload(sessionID, args, directory);
        result = canonical
            ? await runShellGuards(canonical, { ...guardOptions, ...options })
            : { denied: 'Malformed OpenCode shell-tool arguments.' };
    } catch {
        result = { denied: 'OpenCode shell guard could not validate its input or run the managed guards.' };
    }
    if (result.denied !== undefined) throw new Error(result.denied);
    return result.context;
}
