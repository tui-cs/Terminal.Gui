import { createTerminalGui } from './terminal-gui.js';

const toggle = document.querySelector('button');
const status = document.querySelector('output');
export const counter = createTerminalGui(document.querySelector('#counter'), {
    fontSize: 16,
    theme: { background: '#121b22' },
    onOpen() {
        status.textContent = 'Connected';
        toggle.textContent = 'Disconnect';
        toggle.disabled = false;
    },
    onClose(event) {
        status.textContent = event.reason || 'Disconnected';
        toggle.textContent = 'New session';
        toggle.disabled = false;
    }
});

toggle.addEventListener('click', () => {
    toggle.disabled = true;
    if (counter.connected) {
        counter.disconnect();
        return;
    }
    status.textContent = 'Connecting…';
    counter.connect();
});

counter.connect();
