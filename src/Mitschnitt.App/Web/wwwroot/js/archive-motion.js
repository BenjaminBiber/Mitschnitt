// Bewegungen im Folgen-Archiv, nur im Browser: Kassettenflug zwischen Liste und Deck, Umbau des Rasters (FLIP),
// weiches Scrollen, Scroll-Streifen und das Deck, das beim Lesen zusammenklappt. Ohne Layout (Tests) bleibt alles statisch.

const DECK_MIN = 100; // Höhe des zusammengeklappten Decks
const TAPE_MIN = 122; // Breite der kleinen Kassette
const clamp = (value, min, max) => Math.min(max, Math.max(min, value));

/** true, wenn Layout und Web Animations vorhanden sind. */
export function canAnimate() {
  return typeof window !== "undefined" && typeof window.matchMedia === "function" && typeof document.body?.animate === "function";
}

export function rectOf(node) {
  const r = node.getBoundingClientRect();
  return { left: r.left, top: r.top, width: r.width, height: r.height };
}

/**
 * Bewegungen für eine Archiv-Ansicht { index, list, thumb, pane, post }.
 * getDeck() liefert das eingelegte Deck oder null.
 */
export function createMotion({ index, list, thumb, pane, post }, getDeck) {
  const body = document.body;
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)");
  const narrow = window.matchMedia("(max-width: 900px)");
  const flights = new Set();

  /* Scroll-Streifen am rechten Rand der Liste */
  function updateStrip() {
    const visible = index.clientHeight, total = index.scrollHeight, share = Math.min(1, visible / Math.max(1, total));
    thumb.style.height = `${share * 100}%`;
    thumb.style.top = `${(total > visible ? index.scrollTop / (total - visible) : 0) * (1 - share) * 100}%`;
  }

  /* Kassette im Flug: eine Kopie gleitet von from nach to, done läuft am Ziel (oder sofort bei finishFlights). */
  function fly(cassette, from, to, ms, done) {
    const flyer = document.createElement("div");
    flyer.className = "flyer";
    const shadow = document.createElement("span");
    shadow.className = "tape-shadow";
    flyer.append(shadow, cassette.cloneNode(true));
    Object.assign(flyer.style, { left: `${to.left}px`, top: `${to.top}px`, width: `${to.width}px`, height: `${to.height}px` });
    body.appendChild(flyer);
    const dx = from.left + from.width / 2 - (to.left + to.width / 2), dy = from.top + from.height / 2 - (to.top + to.height / 2);
    const s = to.width > 0 ? from.width / to.width : 1;
    const animation = flyer.animate([
      { transform: `translate(${dx}px,${dy}px) scale(${s}) rotate(0deg)` },
      { transform: `translate(${dx * 0.42}px,${dy * 0.5 - 26}px) scale(${((s + 1) / 2) * 1.05}) rotate(${dx < 0 ? 2.5 : -2.5}deg)`, offset: 0.55 },
      { transform: "translate(0,0) scale(1) rotate(0deg)" },
    ], { duration: reduced.matches ? 1 : ms, easing: "cubic-bezier(.6,0,.2,1)", fill: "both" });
    const flight = {
      finish() {
        if (!flights.delete(flight)) return;
        animation.cancel();
        flyer.remove();
        done?.();
      },
    };
    flights.add(flight);
    animation.finished.then(flight.finish, flight.finish);
    return flight;
  }

  /** Beendet laufende Flüge sofort, damit ein neuer Wechsel von festen Plätzen ausgeht. */
  function finishFlights() {
    for (const flight of [...flights]) flight.finish();
  }

  const setCompact = (view) => body.classList.toggle("is-compact", view === "split" || narrow.matches);

  /** Setzt die Ansicht ("index" oder "split") am body, ohne Bewegung. */
  function applyView(view) {
    if (body.dataset.view !== view) body.dataset.view = view;
    setCompact(view);
  }

  /** Nimmt die Ansicht vom body, wenn der Bereich verlassen wird. */
  function clearView() {
    delete body.dataset.view;
    body.classList.remove("is-compact");
  }

  /**
   * Raster umbauen: Übersicht zeigt zwei große Kassetten pro Reihe, die geteilte Ansicht zwei kleine im linken Drittel.
   * Der Wechsel passiert sofort, die Kassetten gleiten von der alten an die neue Stelle (FLIP).
   * Liefert die neuen Plätze je .tape-Element.
   */
  function relayout(view, keep, animate = true) {
    const tapes = [...list.querySelectorAll(".row .tape")], first = tapes.map(rectOf);
    body.dataset.view = view;
    setCompact(view);
    if (keep) keep.scrollIntoView({ block: "center" });
    const finals = new Map(), height = window.innerHeight, off = (r) => r.top > height || r.top + r.height < 0;
    tapes.forEach((tape, i) => {
      const a = first[i], b = rectOf(tape);
      finals.set(tape, b);
      if (!animate || reduced.matches || b.width === 0 || (off(a) && off(b))) return;
      if (Math.abs(a.left - b.left) < 1 && Math.abs(a.top - b.top) < 1 && Math.abs(a.width - b.width) < 1) return;
      tape.animate([
        { transformOrigin: "0 0", transform: `translate(${a.left - b.left}px,${a.top - b.top}px) scale(${a.width / b.width})` },
        { transformOrigin: "0 0", transform: "none" },
      ], { duration: 780, easing: "cubic-bezier(.7,0,.15,1)" });
    });
    if (animate && !reduced.matches) {
      for (const meta of list.querySelectorAll(".row-meta")) {
        meta.animate([{ opacity: 0 }, { opacity: 0, offset: 0.5 }, { opacity: 1 }], { duration: 780, easing: "ease-out" });
      }
    }
    updateStrip();
    return finals;
  }

  /* Das Deck klebt oben und klappt über die ersten Scroll-Pixel zusammen: Die Kassette wird stufenlos kleiner und rückt
     links neben Tasten und Bandlineal. Darunter bleiben Datenzeile und Seitenspalte stehen, nur der Text läuft.
     In der Inhaltsliste zeigt Orange den Lesefortschritt. */
  let geo = null, lastTop = -1;

  function resetDeck(deck) {
    if (!deck?.style) return;
    const tape = deck.querySelector(".deck-tape");
    if (tape) tape.style.transform = "";
    for (const name of ["--k", "--kp", "top"]) deck.style.removeProperty(name);
    deck.classList.remove("is-small");
  }

  function measureDeck() {
    const deck = getDeck();
    geo = null;
    if (!deck || !deck.isConnected) return;
    const tape = deck.querySelector(".deck-tape");
    if (!tape) return;
    tape.style.transform = "";
    deck.style.setProperty("--k", 0);
    deck.style.setProperty("--kp", 0);
    const range = Math.max(1, deck.offsetHeight - DECK_MIN);
    deck.style.top = `${-range}px`; // klebt, sobald nur noch DECK_MIN Pixel zu sehen sind
    const d = deck.getBoundingClientRect(), t = tape.getBoundingClientRect();
    const specs = post.querySelector(".specs");
    post.style.setProperty("--stick-specs", `${DECK_MIN}px`);
    post.style.setProperty("--stick-side", `${DECK_MIN + (specs?.offsetHeight ?? 0) + 24}px`);
    geo = { deck, tape, range, x: t.left - d.left, y: t.top - d.top, w: t.width, pad: parseFloat(getComputedStyle(deck).paddingLeft), rows: [...post.querySelectorAll(".chapters li")] };
    lastTop = -1;
    deckFx();
  }

  function deckFx() {
    if (!geo) return;
    const top = pane.scrollTop;
    if (top === lastTop) return; // nichts Neues in diesem Bild
    lastTop = top;
    const k = clamp(top / geo.range, 0, 1);
    // Die Kassette ist schon nach 75 % des Wegs klein und links, damit sie nie über Tasten und Lineal liegt; die rücken erst danach zur Seite.
    const e0 = clamp(k / 0.75, 0, 1), e = e0 * e0 * (3 - 2 * e0);
    const s = 1 + (TAPE_MIN / geo.w - 1) * e, tx = (geo.pad - geo.x) * e, ty = (geo.range + 12 - geo.y) * k;
    geo.tape.style.transform = k ? `translate(${tx.toFixed(2)}px,${ty.toFixed(2)}px) scale(${s.toFixed(4)})` : "";
    geo.deck.style.setProperty("--k", k.toFixed(4));
    geo.deck.style.setProperty("--kp", clamp((k - 0.4) / 0.4, 0, 1).toFixed(4));
    geo.deck.classList.toggle("is-small", k > 0.98);
    // Lesefortschritt: Er beginnt erst, wenn das Deck zusammengeklappt ist und der Text selbst läuft.
    // Der aktuelle Punkt läuft nach links aus, der nächste wächst gleichzeitig von links nach rechts.
    const rows = geo.rows;
    if (rows.length) {
      const max = pane.scrollHeight - pane.clientHeight, start = Math.min(geo.range, max), span = max - start;
      const x = (span > 0 ? clamp((top - start) / span, 0, 1) : 0) * (rows.length - 1);
      const i = Math.min(rows.length - 1, Math.floor(x)), f = x - i;
      rows.forEach((li, r) => li.style.setProperty("--f", (r === i ? 1 - f : r === i + 1 ? f : 0).toFixed(4)));
    }
  }

  /* Weiches Scrollen mit dem Mausrad: Das Rad setzt nur ein Ziel, die Seite gleitet in jedem Bild ein Stück dorthin.
     Weil die Position hier selbst gesetzt wird, laufen Kassette, Lineal und Liste im selben Bild mit und ruckeln nicht. */
  function smoothWheel(node, onFrame) {
    let pos = 0, target = 0, raf = 0, last = 0, set = -1;
    const step = (now) => {
      if (Math.abs(node.scrollTop - set) > 2) { // jemand anderes hat gescrollt (Sprung, Tastatur): loslassen
        raf = 0;
        return;
      }
      const dt = Math.min(50, now - last);
      last = now;
      target = clamp(target, 0, node.scrollHeight - node.clientHeight);
      const d = target - pos;
      if (Math.abs(d) < 0.4) {
        pos = target;
        raf = 0;
      } else {
        pos += d * (1 - Math.exp(-dt / 90));
        raf = requestAnimationFrame(step);
      }
      node.scrollTop = pos;
      set = node.scrollTop;
      onFrame?.();
    };
    node.addEventListener("wheel", (event) => {
      if (event.ctrlKey || reduced.matches || !event.deltaY) return;
      event.preventDefault();
      if (!raf) {
        pos = target = set = node.scrollTop;
        last = performance.now();
        raf = requestAnimationFrame(step);
      }
      target += event.deltaMode === 1 ? event.deltaY * 40 : event.deltaMode === 2 ? event.deltaY * node.clientHeight : event.deltaY;
    }, { passive: false });
  }

  /** Scrollt den Beitrag zu einem Abschnitt, knapp unter Deck und Datenzeile. */
  function scrollToSection(section) {
    const specs = post.querySelector(".specs");
    const offset = DECK_MIN + (specs?.offsetHeight ?? 0) + 20;
    const top = section.getBoundingClientRect().top - pane.getBoundingClientRect().top + pane.scrollTop - offset;
    pane.scrollTo({ top: Math.max(0, top), behavior: reduced.matches ? "auto" : "smooth" });
  }

  index.addEventListener("scroll", updateStrip, { passive: true });
  pane.addEventListener("scroll", deckFx, { passive: true });
  smoothWheel(pane, deckFx);
  smoothWheel(index);
  window.addEventListener("resize", () => {
    if (!index.isConnected) return;
    updateStrip();
    measureDeck();
  });
  narrow.addEventListener("change", () => {
    if (!index.isConnected) return;
    setCompact(body.dataset.view);
    updateStrip();
  });
  document.fonts?.ready?.then(() => index.isConnected && updateStrip());

  return { fly, finishFlights, relayout, applyView, clearView, measureDeck, resetDeck, updateStrip, scrollToSection };
}
