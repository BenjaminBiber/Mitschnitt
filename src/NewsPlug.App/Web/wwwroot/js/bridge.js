// Bridge zur App nach contracts/webview-bridge.md: Anfrage/Antwort über id, Ereignisse ohne id.

/** Fehler einer Bridge-Anfrage; code ist VALIDATION, NOT_FOUND, CONFLICT, UNAVAILABLE, INTERNAL oder TIMEOUT. */
export class BridgeError extends Error {
  constructor(code, message) {
    super(message);
    this.name = "BridgeError";
    this.code = code;
  }
}

/** Transport über window.chrome.webview; null, wenn die Seite nicht in der App läuft. */
export function webviewTransport(win = globalThis.window) {
  const webview = win?.chrome?.webview;
  if (!webview) {
    return null;
  }
  return {
    post: (message) => webview.postMessage(message),
    subscribe: (handler) => webview.addEventListener("message", (event) => handler(event.data)),
  };
}

/**
 * Erzeugt eine Bridge über einen Transport { post(message), subscribe(handler) }.
 * Ohne Transport schlagen Anfragen mit UNAVAILABLE fehl.
 */
export function createBridge(transport, { timeoutMs = 30000, prefix = "r" } = {}) {
  const pending = new Map();
  const listeners = new Map();
  let counter = 0;

  function receive(message) {
    if (!message || typeof message.type !== "string") {
      return;
    }
    if (message.id !== undefined && message.id !== null) {
      const entry = pending.get(message.id);
      if (!entry || message.type !== `${entry.type}.result`) {
        return;
      }
      pending.delete(message.id);
      clearTimeout(entry.timer);
      if (message.ok) {
        entry.resolve(message.payload ?? null);
      } else {
        const error = message.error ?? {};
        entry.reject(new BridgeError(error.code ?? "INTERNAL", error.message ?? "Unbekannter Fehler"));
      }
      return;
    }
    for (const handler of listeners.get(message.type) ?? []) {
      try {
        handler(message.payload ?? null);
      } catch (error) {
        console.error(`Ereignis ${message.type}:`, error);
      }
    }
  }

  transport?.subscribe(receive);

  return {
    /** Schickt eine Anfrage und liefert das payload der Antwort; options.timeoutMs ersetzt die Wartezeit für diese Anfrage. */
    request(type, payload, options = {}) {
      if (!transport) {
        return Promise.reject(new BridgeError("UNAVAILABLE", "Keine Verbindung zur App."));
      }
      const id = `${prefix}-${++counter}`;
      return new Promise((resolve, reject) => {
        const timer = setTimeout(() => {
          pending.delete(id);
          reject(new BridgeError("TIMEOUT", "Die App antwortet nicht."));
        }, options.timeoutMs ?? timeoutMs);
        pending.set(id, { type, resolve, reject, timer });
        const message = { type, id };
        if (payload !== undefined) {
          message.payload = payload;
        }
        transport.post(message);
      });
    },

    /** Meldet einen Handler für ein Ereignis an; Rückgabe meldet ihn wieder ab. */
    on(type, handler) {
      if (!listeners.has(type)) {
        listeners.set(type, new Set());
      }
      listeners.get(type).add(handler);
      return () => listeners.get(type)?.delete(handler);
    },

    /** Zahl offener Anfragen (für Tests und Ladeanzeigen). */
    get pendingCount() {
      return pending.size;
    },

    receive,
  };
}
