import { chmodSync, constants, lstatSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';

// npm can unpack node-pty's macOS prebuild without the owner's execute bit.
if (process.platform === 'darwin') {
    const root = dirname(createRequire(import.meta.url).resolve('node-pty/package.json'));
    const helper = join(root, 'prebuilds', 'darwin-' + process.arch, 'spawn-helper');
    const stat = lstatSync(helper, { throwIfNoEntry: false });
    if (stat?.isFile() && !(stat.mode & constants.S_IXUSR)) {
        chmodSync(helper, stat.mode | constants.S_IXUSR);
    }
}
