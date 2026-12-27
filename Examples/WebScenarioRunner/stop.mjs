import { setTimeout as delay } from 'node:timers/promises';

const port = Number(process.env.PORT ?? 5178);
try {
    const response = await fetch('http://127.0.0.1:' + port + '/shutdown', {
        method: 'POST',
        headers: { 'X-Scenario-Runner-Stop': '1' },
        signal: AbortSignal.timeout(5000)
    });
    if (!response.ok) throw new Error('HTTP ' + response.status);
    const { pid } = await response.json();
    if (!Number.isSafeInteger(pid) || pid <= 0) throw new Error('Invalid host PID');

    const deadline = Date.now() + 5000;
    while (true) {
        try {
            process.kill(pid, 0);
        } catch (error) {
            if (error.code !== 'ESRCH') throw error;
            break;
        }
        if (Date.now() >= deadline) throw new Error('Host did not exit');
        await delay(50);
    }
    console.log('Scenario Runner stopped.');
} catch (error) {
    if (error.cause?.code === 'ECONNREFUSED') {
        console.log('No Scenario Runner is listening on port ' + port + '.');
    } else {
        console.error('Unable to stop Scenario Runner: ' + error.message);
        process.exitCode = 1;
    }
}
