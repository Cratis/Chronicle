// cratis-ai-managed: harnesses/cursor/hooks.mjs
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { statSync } from 'node:fs';
import { dirname, isAbsolute, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readHookInput, runShellGuards, runWriteGuard } from '../../hooks/scripts/cratis-shell-guards.mjs';

const scripts = resolve(dirname(fileURLToPath(import.meta.url)), '../../hooks/scripts');
const inputLimit = 16 * 1024 * 1024;
const inputDeadlineMs = 2_000;

// The hook is registered fail-closed, where an empty response counts as a failure, so allowing is explicit.
// A denial from any other hook still wins over this answer.
function allow(context = []) {
    return { code: 0, output: { permission: 'allow' }, context };
}

function deny(reason) {
    return { code: 2, output: { permission: 'deny', user_message: reason, agent_message: reason }, context: [reason] };
}

function isDirectory(path) {
    try {
        return isAbsolute(path) && statSync(path).isDirectory();
    } catch {
        return false;
    }
}

function canonicalPayload(payload, tool_name, tool_input) {
    return { hook_event_name: 'PreToolUse', tool_name, tool_input, cwd: payload.cwd, session_id: payload.conversation_id || 'cursor' };
}

async function guardShell(payload, options) {
    const { command } = payload;
    if (typeof command !== 'string' || !command.trim() || command.includes('\0')) return { denied: 'Malformed Cursor shell-hook payload.' };
    return runShellGuards(canonicalPayload(payload, 'Bash', { command }), options);
}

async function guardFileTool(payload, options) {
    const { tool_name: tool, tool_input: input } = payload;
    if (typeof tool !== 'string' || !tool.trim()) return { denied: 'Malformed Cursor file-tool payload.' };
    if (tool !== 'Write' && tool !== 'Delete') return { context: [] };
    const values = [input?.file_path, input?.path].filter(value => value !== undefined);
    const paths = values.filter(value => typeof value === 'string');
    // The Delete arguments are not documented, so an unknown shape must not block every deletion.
    if (!paths.length && tool === 'Delete') return { context: ['The Cratis write guard could not read the file of this Delete call.'] };
    const unreadable = !paths.length || (tool === 'Write' && paths.length < values.length) || paths.some(path => !path.trim() || /\p{Cc}/u.test(path));
    if (unreadable) return { denied: 'This Cursor file-tool call names no file that the write guard can check.' };
    return runWriteGuard(canonicalPayload(payload, 'Edit', {}), paths, options);
}

const eventGuards = { beforeShellExecution: guardShell, preToolUse: guardFileTool };

/** Options are for isolated tests; the native entrypoint uses the managed scripts and deadlines. */
export async function cursorGuard(input, { scriptsDirectory = scripts, executable = 'bash', timeoutMs = 10_000, totalBudgetMs = 20_000, platform = process.platform } = {}) {
    // The guards parse POSIX shell text and Windows sessions run PowerShell, so nothing can be checked there.
    if (platform === 'win32') return allow(['The Cratis guards are not enforced on Windows.']);
    const notes = [];
    const withNotes = result => ({ ...result, context: [...notes, ...result.context] });
    try {
        const payload = JSON.parse(input);
        const event = payload?.hook_event_name;
        const guard = typeof event === 'string' && Object.hasOwn(eventGuards, event) && eventGuards[event];
        if (!guard) return deny('Malformed Cursor hook payload.');
        // Cursor can send a blank cwd. Project hooks run from the project root, so check the call there instead of refusing it.
        if (!isDirectory(payload.cwd)) {
            payload.cwd = process.cwd();
            notes.push('Cursor sent no usable working directory; the Cratis guards used the project folder.');
        }
        const { denied, context } = await guard(payload, { scriptsDirectory, executable, timeoutMs, totalBudgetMs });
        return withNotes(denied === undefined ? allow(context) : deny(denied));
    } catch {
        return withNotes(deny('Cursor guard could not validate its input or run the managed guards.'));
    }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const result = await readHookInput({ limit: inputLimit, deadlineMs: inputDeadlineMs })
        .then(input => cursorGuard(input), () => deny('Malformed or incomplete Cursor hook input.'));
    process.stdout.write(`${JSON.stringify(result.output)}\n`);
    if (result.context.length) process.stderr.write(`${result.context.join('\n')}\n`);
    process.exitCode = result.code;
}
