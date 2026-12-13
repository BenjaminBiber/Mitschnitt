// Minimales DOM für ui.el(): Ansichten lassen sich so ohne Browser zeichnen, durchsuchen und bedienen.
export class FakeNode {
  constructor() { this.childNodes = []; }
  append(...children) { for (const c of children) this.childNodes.push(typeof c === "string" ? new FakeText(c) : c); }
  replaceChildren(...children) { this.childNodes = []; this.append(...children); }
  get textContent() { return this.childNodes.map((c) => c.textContent).join(""); }
  set textContent(value) { this.childNodes = [new FakeText(String(value))]; }
  *descendants() { for (const c of this.childNodes) { yield c; if (c.descendants) yield* c.descendants(); } }
  querySelector(selector) { return this.querySelectorAll(selector)[0] ?? null; }
  querySelectorAll(selector) {
    const [, tag, attr, value] = selector.match(/^(\w*)(?:\[([\w-]+)=([\w.-]+)\])?$/) ?? [];
    return [...this.descendants()].filter((n) => n instanceof FakeElement && (!tag || n.tagName === tag) && (!attr || n.attributes[attr] === value));
  }
}

export class FakeText extends FakeNode {
  constructor(text) { super(); this.text = text; }
  get textContent() { return this.text; }
}

export class FakeElement extends FakeNode {
  constructor(tag) { super(); this.tagName = tag; this.attributes = {}; this.listeners = {}; }
  setAttribute(name, value) { this.attributes[name] = value; if (name === "value") this.value = value; }
  getAttribute(name) { return this.attributes[name] ?? null; }
  removeAttribute(name) { delete this.attributes[name]; }
  addEventListener(type, handler) { (this.listeners[type] ??= []).push(handler); }
  /** Löst ein Ereignis aus; event bekommt target und preventDefault. */
  dispatch(type, event = {}) { for (const h of this.listeners[type] ?? []) h({ target: this, preventDefault() {}, ...event }); }
  click() { this.dispatch("click"); }
}

/** Setzt das Fake-DOM global, bevor Ansichten importiert werden. */
export function installFakeDom() {
  globalThis.Node = FakeNode;
  globalThis.document = { createElement: (tag) => new FakeElement(tag), createTextNode: (text) => new FakeText(text) };
}
