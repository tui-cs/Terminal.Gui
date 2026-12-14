import { chmodSync, constants, lstatSync } from 'node:fs';

// npm can unpack node-pty's macOS prebuild without the owner's execute bit.
if (process.platform === 'darwin') {
    const helper = new URL(`./node_modules/node-pty/prebuilds/darwin-${process.arch}/spawn-helper`, import.meta.url);
    const stat = lstatSync(helper, { throwIfNoEntry: false });
    if (stat?.isFile() && !(stat.mode & constants.S_IXUSR)) {
        chmodSync(helper, stat.mode | constants.S_IXUSR);
    }
}
