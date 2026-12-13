// Kleiner Zustandsspeicher mit Abonnenten; Bereiche laden über loadInto mit Lade-/Fehlerzustand.

export function createStore(initial = {}) {
  let state = { ...initial };
  const subscribers = new Set();

  return {
    get: () => state,
    set(patch) {
      state = { ...state, ...(typeof patch === "function" ? patch(state) : patch) };
      for (const subscriber of subscribers) subscriber(state);
    },
    subscribe(subscriber) {
      subscribers.add(subscriber);
      return () => subscribers.delete(subscriber);
    },
  };
}

/** Zustand eines ladbaren Bereichs: { status: "idle"|"loading"|"ready"|"error", data, error }. */
export const idle = () => ({ status: "idle", data: null, error: null });

/** Lädt per loader() in store[key] und setzt dabei loading, ready oder error. */
export async function loadInto(store, key, loader) {
  const previous = store.get()[key]?.data ?? null;
  store.set({ [key]: { status: "loading", data: previous, error: null } });
  try {
    const data = await loader();
    store.set({ [key]: { status: "ready", data, error: null } });
    return data;
  } catch (error) {
    store.set({ [key]: { status: "error", data: previous, error } });
    return null;
  }
}
