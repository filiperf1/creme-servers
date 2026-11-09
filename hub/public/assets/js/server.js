// Páginas de servidor (/minecraft/, /cs2/): faixa de status ao vivo + botões de copiar.
// O id do servidor vem de <body data-server="...">. Texto externo entra só via textContent.
"use strict";

const LABEL = { online: "Online", offline: "Offline", maintenance: "Em manutenção", unknown: "Status indisponível" };

function setText(id, text) {
  const el = document.getElementById(id);
  if (el) el.textContent = text;
}

async function copyText(text, button) {
  try {
    await navigator.clipboard.writeText(text);
  } catch {
    const ta = document.createElement("textarea");
    ta.className = "visually-hidden";
    ta.value = text;
    document.body.append(ta);
    ta.select();
    document.execCommand("copy");
    ta.remove();
  }
  const original = button.textContent;
  button.textContent = "Copiado";
  button.setAttribute("data-copied", "");
  setTimeout(() => { button.textContent = original; button.removeAttribute("data-copied"); }, 1600);
}

// Qualquer botão com data-copy="texto" vira botão de copiar.
document.querySelectorAll("[data-copy]").forEach((btn) => {
  btn.addEventListener("click", () => copyText(btn.dataset.copy, btn));
});

async function loadStatus() {
  const id = document.body.dataset.server;
  let s = null;
  try {
    const res = await fetch(`/status.json?t=${Date.now()}`, { cache: "no-store" });
    if (!res.ok) throw new Error(res.status);
    const data = await res.json();
    s = (data.servers ?? []).find((x) => x.id === id) ?? null;
    if (s && Date.now() - new Date(data.generated_at).getTime() > 180_000) s = { ...s, status: "unknown" };
  } catch {
    s = null;
  }
  const status = s?.status ?? "unknown";
  const online = status === "online";
  document.getElementById("live-dot").dataset.status = status;
  setText("live-status", LABEL[status] ?? LABEL.unknown);
  const p = s?.players ?? {};
  setText("live-players", online ? `${p.online ?? 0} / ${p.max ?? "?"}` : "—");
  setText("live-extra", online ? (s.map ?? s.version ?? "—") : "—");
  setText("live-mode", online ? (s.mode ?? "—") : "—");
}

loadStatus();
setInterval(loadStatus, 30_000);
document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "visible") loadStatus();
});
