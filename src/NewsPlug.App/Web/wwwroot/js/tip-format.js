// Reine Hilfen für die Tipps-Ansicht: Adressprüfung wie im Host, Zustandsanzeige und Listenpflege.

/** Prüft eine Tipp-Adresse wie der Host (absolut, http/https); gibt den Fehlertext oder null zurück. */
export function tipUrlError(url) {
  const text = (url ?? "").trim();
  if (!text) return "Bitte eine Adresse angeben.";
  let parsed;
  try { parsed = new URL(text); } catch { parsed = null; }
  if (!parsed || !["http:", "https:"].includes(parsed.protocol) || !parsed.hostname) {
    return "Die Adresse muss mit http:// oder https:// beginnen und vollständig sein.";
  }
  return null;
}

/** Kennzeichen des Zustands. */
export function tipStatusBadge(tip) {
  switch (tip?.status) {
    case "TAKEN": return { label: "Übernommen", kind: "accent" };
    case "REJECTED": return { label: "Abgelehnt", kind: "warn" };
    default: return { label: "Offen", kind: "muted" };
  }
}

/** Nur offene Tipps sind löschbar. */
export const canDeleteTip = (tip) => tip?.status === "OPEN";

/** Liste mit neuem Tipp vorne. */
export const withTip = (data, item) => ({ ...data, items: [item, ...(data?.items ?? []).filter((t) => t.id !== item.id)] });

/** Liste ohne den Tipp. */
export const withoutTip = (data, id) => ({ ...data, items: (data?.items ?? []).filter((t) => t.id !== id) });
