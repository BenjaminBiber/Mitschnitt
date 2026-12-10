// Einstellungen: bisher nur der Reiter „Über/Updates“; weitere Reiter (contracts/ui-contract.md) kommen mit dem Bereich Einstellungen.
import { renderAbout } from "./about.js";

export const settingsView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["update"],

  enter(ctx) {
    ctx.actions.loadUpdate();
  },

  render(state, ctx) {
    return renderAbout(state, ctx);
  },
};
