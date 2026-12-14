// Anleitung „Telegram einrichten“ (contracts/ui-contract.md › Einstellungen › Telegram): ein Dialog, der in fünf Schritten
// vom eigenen Bot bis zum verbundenen Chat führt. Jeder Schritt hat eine gezeichnete Abbildung (Skizze im Mitschnitt-Stil,
// kein Bildschirmfoto), kurze Punkte und einen Hinweis; Schritt 4 nimmt den Token entgegen, Schritt 5 verbindet den Chat.
// Was der Dialog tut, kommt über api: { tokenSet(), connection(), saveToken(value), setUpProfile(), connect() }.
// Name, Beschreibung und Bild des Bots setzt Mitschnitt selbst (telegram.profile), gleich nach dem Hinterlegen des Tokens.
import { el, icon, svg } from "./ui.js";
import { openDialog, closeDialog } from "./dialog.js";
import { framed } from "./controls.js";

const INK = "#0c0c0c";
const PAPER = "#fff";
const ORANGE = "#e8541c";
const MUTE = "#676763";
const HAIR = "#d8d8d3";

/** Schritte der Anleitung; Teile eines Punkts sind Text, { b } (fett) oder { code }. */
export const TELEGRAM_GUIDE_STEPS = [
  {
    id: "botfather", title: "BotFather öffnen", picture: "search",
    points: [
      ["Öffne Telegram – auf dem Handy oder am Rechner."],
      ["Suche nach ", { code: "@BotFather" }, " und nimm den Eintrag mit dem ", { b: "blauen Haken" }, ". Das ist der offizielle Bot, mit dem man eigene Bots anlegt."],
      ["Tippe unten auf ", { b: "Starten" }, "."],
    ],
    tip: "Mitschnitt braucht einen eigenen Bot, damit nur du die Folgen bekommst. Das kostet nichts.",
  },
  {
    id: "newbot", title: "Bot anlegen", picture: "newbot",
    points: [
      ["Schreib BotFather ", { code: "/newbot" }, "."],
      [{ b: "Name" }, ": egal, z. B. ", { code: "Mitschnitt" }, ". Mitschnitt benennt den Bot gleich selbst und gibt ihm Bild und Beschreibung."],
      [{ b: "Benutzername" }, ": muss auf ", { code: "bot" }, " enden, z. B. ", { code: "mein_mitschnitt_bot" }, ". Ist er vergeben, probier einen anderen."],
    ],
    tip: "BotFather antwortet auf Englisch – die Skizze zeigt, was ungefähr kommt.",
  },
  {
    id: "token", title: "Token kopieren", picture: "token",
    points: [
      ["BotFather antwortet mit ", { b: "„Done!“" }, " und einem Token – einer langen Zeichenfolge mit Doppelpunkt, etwa ", { code: "123456789:AAH…" }, "."],
      ["Tippe auf den Token, dann kopiert Telegram ihn. Am Rechner: markieren und kopieren."],
    ],
    tip: "Der Token ist wie ein Passwort: Wer ihn hat, kann als dein Bot schreiben. Gib ihn nicht weiter.",
  },
  {
    id: "save", title: "Token hinterlegen", picture: "save",
    points: [
      ["Füge den Token unten ein und tippe auf ", { b: "Hinterlegen" }, "."],
      ["Mitschnitt speichert ihn verschlüsselt auf diesem Rechner und zeigt ihn nie wieder an."],
    ],
    action: "token",
  },
  {
    id: "connect", title: "Chat verbinden", picture: "connect",
    points: [
      ["Öffne deinen neuen Bot – BotFather hat den Link ", { code: "t.me/…" }, " geschickt – und tippe auf ", { b: "Starten" }, " (oder schreib ", { code: "/start" }, ")."],
      ["Tippe dann hier auf ", { b: "Chat verbinden" }, ". Mitschnitt übernimmt genau diesen Chat und schickt dir eine Bestätigung."],
    ],
    tip: "Klappt es nicht, schreib dem Bot noch einmal etwas und verbinde erneut. Folgen gehen nur in diesen einen Chat.",
    action: "connect",
  },
];

const TOKEN_PATTERN = /^\d{5,}:[A-Za-z0-9_-]{30,}$/;

/** Ob ein eingefügter Text wie ein Bot-Token aussieht (Zahlen, Doppelpunkt, mindestens 30 Zeichen). */
export function looksLikeBotToken(value) {
  return TOKEN_PATTERN.test(String(value ?? "").trim());
}

/** Satz zu telegram.profile ({ changed, notes }): was am Bot gesetzt wurde und was nicht; ohne beides null. */
export function describeProfile(profile) {
  const changed = profile?.changed ?? [];
  const notes = profile?.notes ?? [];
  const parts = [];
  if (changed.length > 0) {
    const list = changed.length === 1 ? changed[0] : `${changed.slice(0, -1).join(", ")} und ${changed.at(-1)}`;
    parts.push(`${list} des Bots gesetzt.`);
  }
  parts.push(...notes.map((note) => (/[.!?]$/.test(note) ? note : `${note}.`)));
  return parts.length > 0 ? parts.join(" ") : null;
}

/** Schritt, mit dem die Anleitung beginnt: ohne Token ganz vorn, mit Token beim Verbinden. */
export function guideStart({ tokenSet, connected }) {
  if (connected) return 0;
  return tokenSet ? TELEGRAM_GUIDE_STEPS.findIndex((s) => s.id === "connect") : 0;
}

/** Öffnet die Anleitung; gibt die Steuerung { go, step, close } zurück, ohne Dialog-Element null. */
export function openTelegramGuide(api, { start = 0, returnFocus } = {}) {
  const last = TELEGRAM_GUIDE_STEPS.length - 1;
  let step = Math.min(Math.max(start, 0), last);
  let notice = null; // { kind: "ok"|"error", text } des aktuellen Schritts
  let busy = false;

  const stage = el("div", { class: "guide" });
  const back = el("button", { class: "button button--secondary", type: "button", onclick: () => go(step - 1) }, icon("arrow_back"), "Zurück");
  const next = el("button", { class: "button", type: "button", onclick: () => (step === last ? closeDialog() : go(step + 1)) });
  const counter = el("span", { class: "guide__count" });

  function go(target) {
    if (busy) return;
    const clamped = Math.min(Math.max(target, 0), last);
    if (clamped !== step) notice = null;
    step = clamped;
    draw();
  }

  function draw() {
    const s = TELEGRAM_GUIDE_STEPS[step];
    stage.replaceChildren(
      el("ol", { class: "guide__steps", "aria-label": "Schritte" }, TELEGRAM_GUIDE_STEPS.map((item, i) => el("li", {
        class: i === step ? "is-current" : i < step ? "is-done" : null,
      }, el("button", {
        type: "button", "aria-label": `Schritt ${i + 1}: ${item.title}`, "aria-current": i === step ? "step" : null, onclick: () => go(i),
      }, i < step ? icon("check") : String(i + 1))))),
      el("figure", { class: "guide__pic" }, PICTURES[s.picture](), el("figcaption", { class: "visually-hidden" }, `Skizze: ${s.title}`)),
      el("div", { class: "guide__text" },
        el("h3", { class: "guide__title" }, el("span", { class: "guide__no" }, String(step + 1).padStart(2, "0")), s.title),
        el("ol", { class: "guide__points" }, s.points.map((point) => el("li", {}, point.map(part)))),
        s.action === "token" ? tokenControl() : null,
        s.action === "connect" ? connectControl() : null,
        notice ? el("p", { class: `msg msg--${notice.kind}`, role: notice.kind === "error" ? "alert" : "status" },
          icon(notice.kind === "error" ? "error_outline" : "check_circle"), el("span", {}, notice.text)) : null,
        s.tip ? el("p", { class: "guide__tip" }, icon("lightbulb"), el("span", {}, s.tip)) : null));
    counter.textContent = `Schritt ${step + 1} von ${TELEGRAM_GUIDE_STEPS.length}`;
    back.disabled = step === 0 || busy;
    next.disabled = busy;
    next.replaceChildren(...(step === last ? [icon("check"), "Fertig"] : ["Weiter", icon("arrow_forward")]));
  }

  function tokenControl() {
    const set = api.tokenSet();
    const input = el("input", {
      type: "password", id: "guide-token", autocomplete: "off", spellcheck: "false", "aria-label": "Bot-Token",
      placeholder: set ? "Neuer Token ersetzt den alten" : "123456789:AAH…",
      onkeydown: (event) => { if (event?.key === "Enter") { event.preventDefault?.(); save(); } },
    });
    const save = async () => {
      const value = String(input.value ?? "").trim();
      if (!value) return say("error", "Bitte zuerst den Token einfügen.");
      if (!looksLikeBotToken(value)) return say("error", "Das sieht nicht nach einem Bot-Token aus: Zahlen, Doppelpunkt, dann eine lange Zeichenfolge.");
      await run(async () => {
        await api.saveToken(value);
        let profile;
        try {
          profile = await api.setUpProfile?.();
        } catch (error) {
          notice = { kind: "error", text: `Token hinterlegt, aber Telegram meldet: ${error?.message ?? error}` };
          return;
        }
        const done = describeProfile(profile);
        notice = { kind: "ok", text: `Token hinterlegt.${done ? ` ${done}` : ""} Weiter zum letzten Schritt.` };
      }, "Nicht hinterlegt");
    };
    return el("div", { class: "guide__act" },
      set ? el("p", { class: "guide__state" }, icon("verified_user"), "Ein Token ist hinterlegt.") : null,
      el("div", { class: "secret__ctl" },
        framed(input, { lead: "key" }),
        el("button", { class: `button${busy ? " is-busy" : ""}`, type: "button", disabled: busy, onclick: save }, icon("key"), set ? "Ersetzen" : "Hinterlegen")));
  }

  function connectControl() {
    const connection = api.connection();
    const tokenSet = api.tokenSet();
    return el("div", { class: "guide__act" },
      connection.connected ? el("p", { class: "guide__state" }, icon("link"), `Verbunden mit ${connection.chat}.`) : null,
      el("div", { class: "guide__row" },
        el("button", {
          class: `button${connection.connected ? " button--secondary" : " button--solid"}${busy ? " is-busy" : ""}`, type: "button",
          disabled: busy || !tokenSet,
          onclick: () => run(async () => {
            const status = await api.connect();
            const done = describeProfile(status?.profile);
            notice = { kind: "ok", text: `Verbunden mit ${status?.chatName ?? "deinem Chat"} – die Bestätigung ist in Telegram.${done ? ` ${done}` : ""}` };
          }, "Nicht verbunden"),
        }, icon("link"), busy ? "Einen Moment …" : connection.connected ? "Neu verbinden" : "Chat verbinden"),
        tokenSet ? null : el("small", { class: "muted" }, "Erst in Schritt 4 den Token hinterlegen.")));
  }

  function say(kind, text) {
    notice = { kind, text };
    draw();
  }

  async function run(work, failure) {
    if (busy) return;
    busy = true;
    notice = null;
    draw();
    try {
      await work();
    } catch (error) {
      notice = { kind: "error", text: `${failure}: ${error?.message ?? error}` };
    }
    busy = false;
    draw();
  }

  draw();
  const dialog = openDialog({
    title: "Telegram einrichten",
    body: stage,
    variant: "guide",
    returnFocus,
    footer: [counter, el("span", { class: "guide__spacer" }), back, next],
  });
  return dialog ? { go, step: () => step, close: dialog.close } : null;
}

function part(p) {
  if (typeof p === "string") return p;
  if (p.code) return el("code", {}, p.code);
  return el("b", {}, p.b);
}

// ---------- Abbildungen ----------

const W = 520;
const H = 230;

const pic = (...children) => svg("svg", { class: "guide-art", viewBox: `0 0 ${W} ${H}`, role: "img", "aria-hidden": "true" }, children);

const text = (x, y, value, { size = 12.5, weight = 400, fill = INK, anchor = "start", mono = false } = {}) =>
  svg("text", { x, y, "font-size": size, "font-weight": weight, fill, "text-anchor": anchor, class: mono ? "guide-art__mono" : null }, value);

/** Geschätzte Breite eines Texts in Archivo bzw. Monospace (genügt für Sprechblasen und Markierungen). */
const width = (value, size = 12.5, mono = false) => Math.ceil(String(value).length * size * (mono ? 0.62 : 0.54));

/** Telegram-artiges Fenster als Skizze: Rahmen, Kopf mit Bild und Name, darunter der Inhalt. */
function chatFrame(name, sub, { mark = "B", accent = INK, verified = false } = {}, ...content) {
  return [
    svg("rect", { x: 1, y: 1, width: W - 2, height: H - 2, fill: PAPER, stroke: INK, "stroke-width": 1.5 }),
    svg("line", { x1: 1, y1: 44, x2: W - 1, y2: 44, stroke: INK, "stroke-width": 1.5 }),
    svg("circle", { cx: 28, cy: 23, r: 13, fill: accent }),
    text(28, 27.5, mark, { size: 12, weight: 700, fill: PAPER, anchor: "middle" }),
    text(50, 20, name, { size: 13, weight: 700 }),
    verified ? check(50 + width(name, 13) + 10, 16) : null,
    text(50, 35, sub, { size: 10.5, fill: MUTE }),
    content,
  ];
}

/** Haken-Abzeichen (blauer Haken bei Telegram, hier in Orange). */
function check(cx, cy, r = 7) {
  return svg("g", {},
    svg("circle", { cx, cy, r, fill: ORANGE }),
    svg("path", { d: `M${cx - 3.2} ${cy}l2.2 2.3 4-4.4`, fill: "none", stroke: PAPER, "stroke-width": 1.8, "stroke-linecap": "round", "stroke-linejoin": "round" }));
}

/**
 * Sprechblase; mine steht rechts und ist schwarz. lines: Texte oder { text, mark, mono, bold }.
 * Gibt { node, x, y, w, h, bottom } zurück.
 */
function bubble(y, lines, { mine = false, size = 12.5 } = {}) {
  const items = lines.map((line) => (typeof line === "string" ? { text: line } : line));
  const w = Math.max(...items.map((l) => width(l.text, size, l.mono))) + 22;
  const h = 12 + items.length * 17;
  const x = mine ? W - 16 - w : 16;
  const node = svg("g", {},
    svg("rect", { x: x + (mine ? 3 : 0), y: y + 3, width: w, height: h, fill: mine ? ORANGE : HAIR }),
    svg("rect", { x, y, width: w, height: h, fill: mine ? INK : PAPER, stroke: INK, "stroke-width": 1.2 }),
    items.map((line, i) => {
      const baseline = y + 19 + i * 17;
      return [
        line.mark ? svg("rect", { x: x + 7, y: baseline - 12, width: width(line.text, size, line.mono) + 6, height: 16, fill: ORANGE, opacity: 0.22 }) : null,
        text(x + 10, baseline, line.text, { size, weight: line.bold ? 700 : 400, fill: mine ? PAPER : INK, mono: line.mono }),
      ];
    }));
  return { node, x, y, w, h, bottom: y + h };
}

/** Orange Beschriftung links neben einer Sprechblase. */
const label = (b, value) => text(b.x - 12, b.y + b.h / 2 + 4, value, { size: 11.5, weight: 700, fill: ORANGE, anchor: "end" });

/** Orange Markierung mit Beschriftung: Pfeil von (x1,y1) nach (x2,y2), Text am Anfang. */
function callout(x1, y1, x2, y2, label, anchor = "start") {
  return svg("g", {},
    svg("path", { d: `M${x1} ${y1}L${x2} ${y2}`, stroke: ORANGE, "stroke-width": 1.8, fill: "none" }),
    svg("path", { d: arrowHead(x1, y1, x2, y2), fill: ORANGE }),
    label ? text(x1, y1 - 6, label, { size: 11.5, weight: 700, fill: ORANGE, anchor }) : null);
}

function arrowHead(x1, y1, x2, y2) {
  const angle = Math.atan2(y2 - y1, x2 - x1);
  const p = (a, r) => `${(x2 - Math.cos(angle + a) * r).toFixed(1)} ${(y2 - Math.sin(angle + a) * r).toFixed(1)}`;
  return `M${x2} ${y2}L${p(0.45, 9)}L${p(-0.45, 9)}Z`;
}

const PICTURES = {
  search() {
    return pic(
      svg("rect", { x: 1, y: 1, width: W - 2, height: H - 2, fill: PAPER, stroke: INK, "stroke-width": 1.5 }),
      svg("rect", { x: 14, y: 12, width: W - 28, height: 28, fill: PAPER, stroke: INK, "stroke-width": 1.2 }),
      svg("circle", { cx: 30, cy: 25, r: 6, fill: "none", stroke: INK, "stroke-width": 1.6 }),
      svg("path", { d: "M34.5 29.5l4.5 4.5", stroke: INK, "stroke-width": 1.8 }),
      text(46, 30.5, "@BotFather", { size: 13, weight: 600 }),
      // Treffer: der echte BotFather
      svg("rect", { x: 14, y: 52, width: W - 28, height: 48, fill: "none", stroke: ORANGE, "stroke-width": 2 }),
      svg("circle", { cx: 40, cy: 76, r: 15, fill: INK }),
      text(40, 80.5, "B", { size: 13, weight: 700, fill: PAPER, anchor: "middle" }),
      text(64, 72, "BotFather", { size: 13.5, weight: 700 }),
      check(64 + width("BotFather", 13.5) + 12, 67.5),
      text(64, 89, "Bot", { size: 11, fill: MUTE }),
      text(W - 26, 80, "diesen nehmen", { size: 11.5, weight: 700, fill: ORANGE, anchor: "end" }),
      // Nachahmer ohne Haken
      svg("g", { opacity: 0.4 },
        svg("circle", { cx: 40, cy: 124, r: 15, fill: MUTE }),
        text(64, 120, "BotFather Help", { size: 13.5, weight: 700 }),
        text(64, 137, "Bot", { size: 11, fill: MUTE })),
      text(W - 26, 128, "ohne Haken: nicht nehmen", { size: 11.5, fill: MUTE, anchor: "end" }),
      svg("line", { x1: 14, y1: 160, x2: W - 14, y2: 160, stroke: HAIR }),
      svg("rect", { x: 163, y: 182, width: 200, height: 32, fill: ORANGE }),
      svg("rect", { x: 160, y: 179, width: 200, height: 32, fill: PAPER, stroke: INK, "stroke-width": 1.5 }),
      text(260, 200, "STARTEN", { size: 12.5, weight: 700, anchor: "middle" }),
      callout(64, 196, 152, 196, "dann tippen"));
  },
  newbot() {
    const one = bubble(54, ["/newbot"], { mine: true });
    const two = bubble(one.bottom + 6, ["Alright, a new bot. How are we going to call it?"]);
    const three = bubble(two.bottom + 6, ["Mitschnitt"], { mine: true });
    const four = bubble(three.bottom + 6, ["Now choose a username … It must end in “bot”."]);
    const five = bubble(four.bottom + 6, [{ text: "mein_mitschnitt_bot", mark: true }], { mine: true });
    return pic(chatFrame("BotFather", "Bot", { verified: true }, one.node, two.node, three.node, four.node, five.node),
      label(one, "1  senden"),
      label(three, "2  Name – frei wählbar"),
      label(five, "3  Benutzername – endet auf „bot“"));
  },
  token() {
    const token = "123456789:AAH4kX9…Qe7wZ";
    const reply = bubble(58, [
      { text: "Done! Congratulations on your new bot.", bold: true },
      "You will find it at t.me/mein_mitschnitt_bot.",
      "Use this token to access the HTTP API:",
      { text: token, mark: true, mono: true },
      "Keep your token secure.",
    ]);
    return pic(chatFrame("BotFather", "Bot", { verified: true }, reply.node),
      callout(440, 150, 16 + 10 + width(token, 12.5, true) + 12, 125, "antippen = kopiert", "middle"),
      text(16, 196, "Nur du brauchst ihn – gleich in Mitschnitt einfügen.", { size: 11.5, fill: MUTE }));
  },
  save() {
    return pic(
      svg("rect", { x: 1, y: 1, width: W - 2, height: H - 2, fill: PAPER, stroke: INK, "stroke-width": 1.5 }),
      text(20, 34, "Telegram", { size: 11, weight: 700, fill: MUTE }),
      svg("rect", { x: 20, y: 46, width: 168, height: 36, fill: PAPER, stroke: INK, "stroke-width": 1.2, "stroke-dasharray": "4 3" }),
      text(32, 69, "123456789:AAH4…", { size: 12.5, mono: true }),
      callout(196, 64, 252, 64, ""),
      text(224, 52, "einfügen", { size: 11.5, weight: 700, fill: ORANGE, anchor: "middle" }),
      text(260, 34, "Mitschnitt", { size: 11, weight: 700, fill: MUTE }),
      svg("rect", { x: 260, y: 46, width: 240, height: 36, fill: PAPER, stroke: INK, "stroke-width": 1.5 }),
      svg("circle", { cx: 278, cy: 64, r: 5, fill: "none", stroke: INK, "stroke-width": 1.6 }),
      svg("path", { d: "M283 64h10M290 64v4", stroke: INK, "stroke-width": 1.6, fill: "none" }),
      text(302, 69, "• • • • • • • • •", { size: 12 }),
      svg("rect", { x: 404, y: 52, width: 90, height: 24, fill: INK }),
      text(449, 68, "Hinterlegen", { size: 11.5, weight: 700, fill: PAPER, anchor: "middle" }),
      // Schloss: verschlüsselt
      svg("rect", { x: 152, y: 128, width: 22, height: 18, fill: ORANGE }),
      svg("path", { d: "M156 128v-5a7 7 0 0 1 14 0v5", stroke: INK, "stroke-width": 1.8, fill: "none" }),
      text(186, 136, "verschlüsselt gespeichert", { size: 12.5, weight: 700 }),
      text(186, 152, "nie wieder angezeigt, nie im Log", { size: 11.5, fill: MUTE }),
      svg("rect", { x: 152, y: 176, width: 88, height: 22, fill: "none", stroke: ORANGE, "stroke-width": 1.5 }),
      text(196, 191, "hinterlegt", { size: 11.5, weight: 700, fill: ORANGE, anchor: "middle" }),
      text(248, 191, "steht danach in der App", { size: 11.5, fill: MUTE }));
  },
  connect() {
    const start = bubble(56, ["/start"], { mine: true });
    const reply = bubble(start.bottom + 8, [{ text: "Mitschnitt", bold: true }, "Verbunden. Ab jetzt kommen deine Folgen hier an."]);
    return pic(chatFrame("Mitschnitt", "dein Bot", { mark: "M", accent: ORANGE }, start.node, reply.node,
      svg("line", { x1: 1, y1: 176, x2: W - 1, y2: 176, stroke: HAIR }),
      svg("rect", { x: 16, y: 188, width: W - 32, height: 28, fill: PAPER, stroke: INK, "stroke-width": 1.2 }),
      text(W / 2, 206.5, "STARTEN  ·  sendet /start", { size: 12, weight: 700, anchor: "middle" })),
      label(start, "1  „Starten“ tippen oder /start schreiben"),
      text(260, 160, "2  dann in Mitschnitt „Chat verbinden“ – die Bestätigung kommt hier an", { size: 11.5, weight: 700, fill: ORANGE, anchor: "middle" }));
  },
};
