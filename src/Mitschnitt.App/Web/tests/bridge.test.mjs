import { test } from "node:test";
import assert from "node:assert/strict";
import { createBridge, BridgeError, webviewTransport, hostTransport, selectTransport, HOST_RECEIVE } from "../wwwroot/js/bridge.js";

function fakeTransport() {
  const sent = [];
  let handler = null;
  return {
    sent,
    post: (message) => sent.push(message),
    subscribe: (h) => { handler = h; },
    deliver: (message) => handler(message),
  };
}

test("Anfrage trägt type, id und payload und löst mit dem payload der Antwort auf", async () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport);
  const promise = bridge.request("episodes.list", { page: 1 });
  assert.deepEqual(transport.sent[0], { type: "episodes.list", id: "r-1", payload: { page: 1 } });
  transport.deliver({ type: "episodes.list.result", id: "r-1", ok: true, payload: { items: [] } });
  assert.deepEqual(await promise, { items: [] });
  assert.equal(bridge.pendingCount, 0);
});

test("Anfrage ohne payload schickt kein payload-Feld", () => {
  const transport = fakeTransport();
  createBridge(transport, { timeoutMs: 1 }).request("app.version").catch(() => {});
  assert.deepEqual(transport.sent[0], { type: "app.version", id: "r-1" });
});

test("Antworten werden über die id zugeordnet, auch in anderer Reihenfolge", async () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport);
  const a = bridge.request("a");
  const b = bridge.request("b");
  transport.deliver({ type: "b.result", id: "r-2", ok: true, payload: "B" });
  transport.deliver({ type: "a.result", id: "r-1", ok: true, payload: "A" });
  assert.equal(await a, "A");
  assert.equal(await b, "B");
});

test("Fehlerantwort wird zu BridgeError mit code und message", async () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport);
  const promise = bridge.request("run.start");
  transport.deliver({ type: "run.start.result", id: "r-1", ok: false, error: { code: "CONFLICT", message: "Lauf aktiv" } });
  await assert.rejects(promise, (error) => error instanceof BridgeError && error.code === "CONFLICT" && error.message === "Lauf aktiv");
});

test("Antwort mit falschem Typ oder unbekannter id wird ignoriert", async () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport, { timeoutMs: 50 });
  bridge.request("a").catch(() => {});
  transport.deliver({ type: "x.result", id: "r-1", ok: true });
  transport.deliver({ type: "a.result", id: "r-99", ok: true });
  transport.deliver(null);
  transport.deliver("Text");
  assert.equal(bridge.pendingCount, 1);
});

test("Zeitüberschreitung liefert TIMEOUT", async () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport, { timeoutMs: 5 });
  await assert.rejects(bridge.request("a"), (error) => error.code === "TIMEOUT");
  assert.equal(bridge.pendingCount, 0);
});

test("Wartezeit lässt sich je Anfrage setzen", async () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport, { timeoutMs: 60000 });
  await assert.rejects(bridge.request("a", undefined, { timeoutMs: 5 }), (error) => error.code === "TIMEOUT");
  assert.equal(bridge.pendingCount, 0);
});

test("ohne Transport schlagen Anfragen mit UNAVAILABLE fehl", async () => {
  const bridge = createBridge(null);
  await assert.rejects(bridge.request("a"), (error) => error.code === "UNAVAILABLE");
});

test("Ereignisse ohne id erreichen die angemeldeten Handler, Abmelden wirkt", () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport);
  const received = [];
  const off = bridge.on("run.progress", (payload) => received.push(payload));
  bridge.on("run.progress", () => { throw new Error("Handlerfehler darf andere nicht stören"); });
  const originalError = console.error;
  console.error = () => {};
  try {
    transport.deliver({ type: "run.progress", payload: { step: "ANALYZE" } });
    off();
    transport.deliver({ type: "run.progress", payload: { step: "SCRIPT" } });
  } finally {
    console.error = originalError;
  }
  assert.deepEqual(received, [{ step: "ANALYZE" }]);
});

test("webviewTransport ist null außerhalb der WebView", () => {
  assert.equal(webviewTransport({}), null);
  assert.equal(webviewTransport(undefined), null);
});

test("webviewTransport nutzt postMessage und message-Ereignisse", () => {
  const posted = [];
  let listener = null;
  const win = { chrome: { webview: { postMessage: (m) => posted.push(m), addEventListener: (type, l) => { if (type === "message") listener = l; } } } };
  const transport = webviewTransport(win);
  const seen = [];
  transport.post({ type: "a" });
  transport.subscribe((data) => seen.push(data));
  listener({ data: { type: "b" } });
  assert.deepEqual(posted, [{ type: "a" }]);
  assert.deepEqual(seen, [{ type: "b" }]);
});

test("hostTransport schickt JSON-Text an invokeCSharpAction und empfängt über die Empfangsfunktion", () => {
  const sent = [];
  const win = { invokeCSharpAction: (text) => sent.push(text) };
  const transport = hostTransport(win);
  const seen = [];
  transport.subscribe((message) => seen.push(message));
  transport.post({ type: "a", id: "r-1", payload: { text: "„Ä“ 😀" } });
  win[HOST_RECEIVE]('{"type":"b","payload":{"x":1}}');
  win[HOST_RECEIVE]("kein json");
  assert.deepEqual(sent, ['{"type":"a","id":"r-1","payload":{"text":"„Ä“ 😀"}}']);
  assert.deepEqual(seen, [{ type: "b", payload: { x: 1 } }]);
});

test("hostTransport sucht invokeCSharpAction erst beim Senden", async () => {
  const win = {};
  const bridge = createBridge(hostTransport(win), { timeoutMs: 1000 });
  await assert.rejects(bridge.request("app.version"), (error) => error instanceof BridgeError && error.code === "UNAVAILABLE");
  assert.equal(bridge.pendingCount, 0);

  win.invokeCSharpAction = (text) => {
    const message = JSON.parse(text);
    queueMicrotask(() => win[HOST_RECEIVE](JSON.stringify({ type: `${message.type}.result`, id: message.id, ok: true, payload: { version: "1.0.0" } })));
  };
  assert.deepEqual(await bridge.request("app.version"), { version: "1.0.0" });
});

test("selectTransport nimmt die WebView2, sonst die Avalonia-Hülle", () => {
  const posted = [];
  const wpf = { chrome: { webview: { postMessage: (m) => posted.push(m), addEventListener: () => {} } }, invokeCSharpAction: () => assert.fail("falscher Transport") };
  selectTransport(wpf).post({ type: "a" });
  assert.deepEqual(posted, [{ type: "a" }]);

  const sent = [];
  selectTransport({ invokeCSharpAction: (text) => sent.push(text) }).post({ type: "b" });
  assert.deepEqual(sent, ['{"type":"b"}']);
  assert.equal(selectTransport(undefined), null);
});

test("selectTransport empfängt mit WebView2 auch über die Avalonia-Hülle (Windows)", async () => {
  const listeners = [];
  const posted = [];
  const win = { chrome: { webview: { postMessage: (m) => posted.push(m), addEventListener: (_, l) => listeners.push(l) } } };
  const bridge = createBridge(selectTransport(win));
  const pending = bridge.request("app.version");
  const { id } = posted[0];
  win[HOST_RECEIVE](JSON.stringify({ type: "app.version.result", id, ok: true, payload: { version: "1.0.0" } }));
  assert.deepEqual(await pending, { version: "1.0.0" });
  assert.equal(listeners.length, 1);
});
