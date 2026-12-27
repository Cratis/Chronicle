// cratis-ai-managed: hooks/scripts/cratis-guard-writes-descendants.mjs
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as filesystem from 'node:fs';
import { basename, dirname, join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { TextDecoder } from 'node:util';

const entryDecoder = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true });

function patternExpression(pattern) {
    return new RegExp(`^${pattern.split('*').map(part => part.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('.*')}$`, 'is');
}

/** The folders a nested pattern passes through: `<any>/.opencode/plugins/<any>` gives .opencode and .opencode/plugins. */
function folderPatterns(pattern) {
    const parts = pattern.split('/');
    return parts.slice(2).map((_, index) => parts.slice(0, index + 2).join('/'));
}

/** A pattern with a slash names a nested path; every other pattern names a file or folder at any depth. */
function entryMatchers(patterns) {
    const nested = patterns.filter(pattern => pattern.includes('/'));
    const matcher = values => {
        const expressions = values.map(patternExpression);
        return value => expressions.some(expression => expression.test(value));
    };
    return {
        name: matcher(patterns.filter(pattern => !pattern.includes('/'))),
        path: matcher(nested),
        folder: matcher(nested.flatMap(folderPatterns)),
    };
}

function unchanged(before, after) {
    return ['dev', 'ino', 'mtimeMs', 'ctimeMs'].every(field => before[field] === after[field]);
}

function unlinkedDirectory(metadata) {
    return metadata.isDirectory() && !metadata.isSymbolicLink();
}

function absentAsFalse(read) {
    try { return read(); }
    catch (error) {
        if (error.code === 'ENOENT' || error.code === 'ENOTDIR') return false;
        throw error;
    }
}

function existingDirectory(path, fs) {
    return absentAsFalse(() => fs.statSync(path).isDirectory());
}

function exists(path, fs) {
    return absentAsFalse(() => Boolean(fs.lstatSync(path)));
}

/** Ask the filesystem, so a case-insensitive one recognizes the same checkouts as Git does. */
function isCheckout(folder, fs) {
    return exists(join(folder, '.git'), fs);
}

function inventoryBudget(now, maxEntries, maxMs) {
    const started = now();
    let entries = 0;
    return (additional = 0) => {
        entries += additional;
        if (entries > maxEntries || now() - started > maxMs) throw new Error('inventory limit');
    };
}

/**
 * No harness starts in an installed package, so a settings file shipped inside one controls nothing.
 * Only a node_modules folder within the checkout that owns the path counts, not one that holds the checkout.
 */
function insideDependency(path, context) {
    let dependency = false;
    for (let folder = path; ; folder = dirname(folder)) {
        context.budget(1);
        if (isCheckout(folder, context.fs)) return dependency;
        if (basename(folder) === 'node_modules') dependency = true;
        if (dirname(folder) === folder) return false;
    }
}

/**
 * Removing a folder also removes the settings addressed through a linked settings folder inside it.
 * Follow only the levels a protected pattern names, and judge the addressed path instead of the link target.
 */
function inspectSettingsFolder(path, context) {
    if (!context.matches.folder(path) || !existingDirectory(path, context.fs)) return 0;
    for (const entry of context.fs.readdirSync(path, { encoding: 'buffer' })) {
        context.budget(1);
        const child = join(path, entryDecoder.decode(entry));
        if (context.matches.path(child) || inspectSettingsFolder(child, context)) return 1;
    }
    return 0;
}

function inspectEntry(frame, name, context, stack) {
    context.budget(1);
    const path = join(frame.path, name);
    if (context.matches.name(name) || !frame.dependency && context.matches.path(path)) return 1;
    const metadata = context.fs.lstatSync(path);
    if (unlinkedDirectory(metadata)) stack.push({ path, dependency: frame.dependency || name === 'node_modules' });
    return metadata.isSymbolicLink() && !frame.dependency ? inspectSettingsFolder(path, context) : 0;
}

function inspectDirectory({ path, dependency }, context, stack) {
    const before = context.fs.lstatSync(path);
    if (!unlinkedDirectory(before)) throw new Error('directory changed');
    stack.push({ path, before });
    const entries = context.fs.readdirSync(path, { encoding: 'buffer' });
    const frame = { path, dependency: dependency && !isCheckout(path, context.fs) };
    for (const entry of entries) {
        // Decode losslessly or refuse the inventory; replacement characters can hide names.
        const name = entryDecoder.decode(entry);
        if (inspectEntry(frame, name, context, stack)) return 1;
    }
    return 0;
}

function inspectFrame(frame, context, stack) {
    if (frame.before) {
        if (!unchanged(frame.before, context.fs.lstatSync(frame.path))) throw new Error('directory changed');
        return 0;
    }
    // An exempt visit skips nested settings, so it must not stand in for a visit without the exemption.
    const visit = `${frame.dependency ? 'dependency' : 'owned'}:${frame.path}`;
    if (context.visited.has(visit)) return 0;
    context.visited.add(visit);
    return inspectDirectory(frame, context, stack);
}

function walk(root, dependency, context) {
    const stack = [{ path: root, dependency }];
    while (stack.length) {
        context.budget();
        if (inspectFrame(stack.pop(), context, stack)) return 1;
    }
    return 0;
}

function inspectOperand(operand, context) {
    context.budget();
    if (!existingDirectory(operand, context.fs)) return 0;
    const root = context.fs.realpathSync(operand);
    // A link outside node_modules addresses the settings as the checkout's own, wherever its target is stored.
    const dependency = insideDependency(operand, context);
    if (root !== operand && !dependency && inspectSettingsFolder(operand, context)) return 1;
    if (walk(root, dependency && insideDependency(root, context), context)) return 1;
    if (context.fs.realpathSync(operand) !== root) throw new Error('operand changed');
    return 0;
}

// Injection is for deterministic specs only; the CLI always uses the fixed production limits.
// No file contents, input evaluation, or general symlink traversal are involved; only linked settings folders are listed.
export function inspectDescendants(paths, patterns, { fs = filesystem, now = () => performance.now(), maxEntries = 250000, maxMs = 5000 } = {}) {
    const context = { fs, visited: new Set(), matches: entryMatchers(patterns), budget: inventoryBudget(now, maxEntries, maxMs) };
    try {
        for (const operand of paths) {
            if (inspectOperand(operand, context)) return 1;
        }
        context.budget();
        return 0;
    } catch { return 2; }
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
    const [countText, ...values] = process.argv.slice(2);
    const count = Number(countText);
    process.exitCode = Number.isInteger(count) && count > 0 && count <= values.length
        ? inspectDescendants(values.slice(count), values.slice(0, count)) : 2;
}
