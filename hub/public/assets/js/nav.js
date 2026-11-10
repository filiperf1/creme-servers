// Menu do topo: acende a bolinha de status ao lado de cada servidor (mesmo status.json da página inicial).
"use strict";
(function () {
  const dots = document.querySelectorAll("[data-nav-status]");
  if (!dots.length) return;
  async function atualizar() {
    try {
      const r = await fetch(`/status.json?t=${Date.now()}`, { cache: "no-store" });
      if (!r.ok) return;
      const { servers = [] } = await r.json();
      for (const d of dots) {
        const s = servers.find((x) => x.id === d.dataset.navStatus);
        if (!s) continue;
        d.dataset.status = s.status;
        d.hidden = false;
        d.title = s.status === "online" ? "Online" : s.status === "maintenance" ? "Em manutenção" : "Offline";
      }
    } catch { /* sem status: as bolinhas ficam escondidas */ }
  }
  atualizar();
  setInterval(atualizar, 60000);
})();
