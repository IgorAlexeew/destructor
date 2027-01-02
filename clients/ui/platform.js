// A closed transport to the native host. Neither OAuth codes nor session
// tokens cross this boundary. Android transfers a port only to our local origin.
const pending = new Map();
let serial = 0;
const events = new EventTarget();
function receive(event) {
  const msg = typeof event.data === 'string' ? JSON.parse(event.data) : event.data;
  if (msg.event) {
    events.dispatchEvent(new CustomEvent(msg.event, { detail: msg.value }));
    return;
  }
  const callback = pending.get(msg.id);
  if (callback) {
    pending.delete(msg.id);
    clearTimeout(callback.timer);
    if (msg.error) callback.reject(new Error(msg.error));
    else callback.resolve(msg.value);
  }
}
export const isWindows = !!window.chrome?.webview;
const transport = new Promise(resolve => {
  if (isWindows) {
    const edge = window.chrome.webview;
    edge.addEventListener('message', receive);
    resolve(payload => edge.postMessage(payload));
  } else {
    window.addEventListener('message', event => {
      if (event.data !== 'destructor' || event.ports.length !== 1) return;
      const port = event.ports[0];
      port.onmessage = receive;
      resolve(payload => port.postMessage(JSON.stringify(payload)));
    }, { once: true });
  }
});
export async function call(op, value = {}) {
  const send = await transport;
  const id = ++serial;
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => {
      if (pending.delete(id)) reject(new Error('timeout'));
    }, op === 'installUpdate' ? 135000 : 35000);
    pending.set(id, { resolve, reject, timer });
    send({ id, op, value });
  });
}
export function on(event, handler) {
  const listener = e => handler(e.detail);
  events.addEventListener(event, listener);
  return () => events.removeEventListener(event, listener);
}
