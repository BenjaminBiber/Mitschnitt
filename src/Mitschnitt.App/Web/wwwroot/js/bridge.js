// Bridge zur App nach contracts/webview-bridge.md: Anfrage/Antwort über id, Ereignisse ohne id.

/** Fehler einer Bridge-Anfrage; code ist VALIDATION, NOT_FOUND, CONFLICT, BLOCKED, UNAVAILABLE, INTERNAL oder TIMEOUT. */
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

/** Name der Empfangsfunktion, über die die Avalonia-Hülle Antworten und Ereignisse als JSON-Text zustellt. */
export const HOST_RECEIVE = "__mitschnittReceive";

/**
 * Transport der Avalonia-Hülle (docs/plan-mac-windows.md › 4.3): Web → Host über invokeCSharpAction(JSON-Text),
 * Host → Web über window.__mitschnittReceive(JSON-Text). invokeCSharpAction stellt das WebView bereit; es wird erst
 * beim Senden gesucht, weil es nicht in jedem WebView vor den Modulen da ist. null ohne Fenster.
 */
export function hostTransport(win = globalThis.window) {
  if (!win) {
    return null;
  }
  return {
    post: (message) => {
      if (typeof win.invokeCSharpAction !== "function") {
        throw new BridgeError("UNAVAILABLE", "Keine Verbindung zur App.");
      }
      win.invokeCSharpAction(JSON.stringify(message));
    },
    subscribe: (handler) => {
      win[HOST_RECEIVE] = (text) => {
        let message;
        try {
          message = typeof text === "string" ? JSON.parse(text) : text;
        } catch (error) {
          console.error("Nachricht der App ist kein JSON:", error);
          return;
        }
        handler(message);
      };
    },
  };
}

/**
 * Wählt den Transport beim Start: WebView2, wenn vorhanden, sonst die Avalonia-Hülle. Unter Windows nutzt auch die
 * Avalonia-Hülle WebView2, stellt Antworten aber über window.__mitschnittReceive zu; mit WebView2 wird deshalb auf
 * beiden Wegen empfangen.
 */
export function selectTransport(win = globalThis.window) {
  const webview = webviewTransport(win);
  if (!webview) {
    return hostTransport(win);
  }
  const host = hostTransport(win);
  return {
    post: webview.post,
    subscribe: (handler) => {
      webview.subscribe(handler);
      host.subscribe(handler);
    },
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
        try {
          transport.post(message);
        } catch (error) {
          pending.delete(id);
          clearTimeout(timer);
          reject(error instanceof BridgeError ? error : new BridgeError("UNAVAILABLE", "Keine Verbindung zur App."));
        }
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
