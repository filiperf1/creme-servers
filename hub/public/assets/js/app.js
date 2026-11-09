// Hub Crème de la Crème — busca status.json e pix.json e monta a página.
// Sem dependências. Todo texto vindo dos servidores entra via textContent (nunca innerHTML).
"use strict";

const REFRESH_MS = 30_000;
const STATUS_LABEL = {
  online: "Online",
  offline: "Offline",
  maintenance: "Em manutenção",
  unknown: "Status indisponível",
};

let lastGenerated = null;

// Cria elementos de forma segura: h("div", {class: "x"}, "texto", filho)
function h(tag, attrs = {}, ...children) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (v === null || v === undefined || v === false) continue;
    if (k === "class") el.className = v;
    else if (k.startsWith("on")) el.addEventListener(k.slice(2), v);
    else el.setAttribute(k, v === true ? "" : v);
  }
  for (const c of children.flat()) {
    if (c === null || c === undefined || c === false) continue;
    el.append(c instanceof Node ? c : document.createTextNode(String(c)));
  }
  return el;
}

async function copyText(text, button) {
  try {
    await navigator.clipboard.writeText(text);
  } catch {
    // fallback para navegadores sem clipboard API (ou http)
    const ta = h("textarea", { class: "visually-hidden" }, text);
    document.body.append(ta);
    ta.select();
    document.execCommand("copy");
    ta.remove();
  }
  const original = button.textContent;
  button.textContent = "Copiado";
  button.setAttribute("data-copied", "");
  setTimeout(() => {
    button.textContent = original;
    button.removeAttribute("data-copied");
  }, 1600);
}

function copyButton(text, label = "Copiar", extraClass = "") {
  const btn = h("button", { class: `btn ${extraClass}`.trim(), type: "button" }, label);
  btn.addEventListener("click", () => copyText(text, btn));
  return btn;
}

function statusBadge(status) {
  return h("span", { class: "status" },
    h("span", { class: "dot", "data-status": status }),
    STATUS_LABEL[status] ?? STATUS_LABEL.unknown);
}

function serverCard(s) {
  const online = s.status === "online";
  const players = s.players ?? {};

  const meta = h("dl", { class: "meta" },
    h("div", {}, h("dt", {}, "Jogadores"),
      h("dd", {}, online ? `${players.online ?? 0} / ${players.max ?? "?"}` : "—")),
    s.map
      ? h("div", {}, h("dt", {}, "Mapa"), h("dd", { title: s.map }, online ? s.map : "—"))
      : h("div", {}, h("dt", {}, "Versão"), h("dd", { title: s.version ?? "" }, online && s.version ? s.version : "—")),
  );

  const names = online && players.names?.length
    ? h("ul", { class: "players", "aria-label": "Jogando agora" }, players.names.map((n) => h("li", {}, n)))
    : null;

  const howto = s.join?.length
    ? h("details", { class: "howto" },
        h("summary", {}, "Como entrar"),
        h("ol", {}, s.join.map((step) => h("li", {}, step))))
    : null;

  return h("article", { class: "card", "aria-label": s.name },
    h("div", { class: "card-top" },
      h("div", {}, h("p", { class: "card-game" }, s.game ?? ""), h("h3", { class: "card-title" }, s.name)),
      statusBadge(s.status)),
    s.description ? h("p", { class: "card-desc" }, s.description) : null,
    s.address ? h("div", { class: "address" }, h("code", {}, s.address), copyButton(s.address)) : null,
    meta,
    names,
    howto,
    s.page ? h("a", { class: "card-link", href: s.page }, "Guia e comandos →") : null,
  );
}

function renderServers(data) {
  const box = document.getElementById("servers");
  // preserva quais "Como entrar" estavam abertos entre atualizações
  const open = new Set([...box.querySelectorAll("details[open]")].map((d) => d.closest(".card")?.getAttribute("aria-label")));
  const servers = data?.servers ?? [];
  if (!servers.length) {
    box.replaceChildren(h("p", { class: "empty" }, "Nenhum servidor cadastrado no momento."));
  } else {
    box.replaceChildren(...servers.map(serverCard));
    box.querySelectorAll(".card").forEach((card) => {
      if (open.has(card.getAttribute("aria-label"))) card.querySelector("details")?.setAttribute("open", "");
    });
  }

  const total = servers.length;
  const up = servers.filter((s) => s.status === "online").length;
  document.getElementById("summary-dot").dataset.status = up ? "online" : total ? "offline" : "unknown";
  document.getElementById("summary-text").textContent =
    total ? `${up} de ${total} ${total === 1 ? "servidor" : "servidores"} online` : "Nenhum servidor cadastrado";
}

function renderUnavailable() {
  document.getElementById("summary-dot").dataset.status = "unknown";
  document.getElementById("summary-text").textContent = "Status indisponível no momento";
  const box = document.getElementById("servers");
  if (!box.querySelector(".card")) {
    box.replaceChildren(h("p", { class: "notice" }, "Não foi possível carregar o status. Tente de novo em instantes."));
  }
}

function relativeTime(iso) {
  const secs = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 1000));
  if (secs < 10) return "agora mesmo";
  if (secs < 60) return `há ${secs} s`;
  const mins = Math.round(secs / 60);
  if (mins < 60) return `há ${mins} min`;
  return new Date(iso).toLocaleString("pt-BR", { dateStyle: "short", timeStyle: "short" });
}

function renderUpdated() {
  document.getElementById("updated").textContent =
    lastGenerated ? `Status verificado ${relativeTime(lastGenerated)}` : "—";
}

async function loadStatus() {
  try {
    const res = await fetch(`/status.json?t=${Date.now()}`, { cache: "no-store" });
    if (!res.ok) throw new Error(res.status);
    const data = await res.json();
    lastGenerated = data.generated_at;
    // se o gerador parou há mais de 3 minutos, não confie no "online"
    if (Date.now() - new Date(lastGenerated).getTime() > 180_000) {
      data.servers = (data.servers ?? []).map((s) => ({ ...s, status: "unknown" }));
    }
    renderServers(data);
  } catch {
    renderUnavailable();
  }
  renderUpdated();
}

async function loadPix() {
  const box = document.getElementById("donate");
  try {
    const res = await fetch("/pix.json", { cache: "no-cache" });
    if (!res.ok) return;
    const pix = await res.json();
    if (!pix.enabled) return;
    box.replaceChildren(
      h("div", { class: "donate" },
        h("img", { class: "qr", src: `/${pix.qr}?v=${encodeURIComponent(pix.brcode.slice(-4))}`,
                   alt: "QR Code Pix para doação", width: 200, height: 200 }),
        h("div", {},
          h("h3", {}, "Doe qualquer valor via Pix"),
          h("p", {}, "Aponte a câmera do app do banco para o QR Code, ou copie o código abaixo e use “Pix Copia e Cola”."),
          h("textarea", { class: "pix-code", readonly: true, rows: 3, "aria-label": "Pix copia e cola" }, pix.brcode),
          copyButton(pix.brcode, "Copiar código Pix", "btn-primary"),
          h("p", { class: "pix-key" }, `Chave: ${pix.chave} · ${pix.nome}`))));
  } catch {
    /* mantém o "Em breve" */
  }
}

loadStatus();
loadPix();
setInterval(loadStatus, REFRESH_MS);
setInterval(renderUpdated, 5_000);
document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "visible") loadStatus();
});
