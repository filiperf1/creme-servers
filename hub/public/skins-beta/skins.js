// Página de skins (beta). Lê o catálogo estático e conversa com /skins-beta/api/.
"use strict";

const API = "/skins-beta/api/";
const LIMITE_BUSCA = 150;
const DESGASTES = [0.01, 0.10, 0.25, 0.40, 0.60];

const state = {
  cat: null,
  me: { logged: false },
  load: null,
  team: "ct",          // "t" | "ct"
  both: false,       // por padrão salva só no time selecionado
  tab: "armas",
  q: "",
  dlg: null,           // { kind, item, paint }
};

const $ = (s, r = document) => r.querySelector(s);
const teamNum = () => (state.team === "t" ? "2" : "3");
const teamName = (t = state.team) => (t === "t" ? "TR" : "CT");
const teams = () => (state.both ? [2, 3] : [Number(teamNum())]);
const norm = (s) => String(s || "").normalize("NFD").replace(/\p{Diacritic}/gu, "").toLowerCase();

// Cria elementos sem innerHTML (todo texto entra como texto).
function el(tag, attrs = {}, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (v == null || v === false) continue;
    if (k === "class") e.className = v;
    else if (k === "text") e.textContent = v;
    else if (k.startsWith("on")) e.addEventListener(k.slice(2), v);
    else e.setAttribute(k, v === true ? "" : v);
  }
  for (const k of kids.flat(Infinity)) if (k != null) e.append(k);
  return e;
}

async function api(path, body) {
  const opts = body === undefined
    ? { credentials: "same-origin" }
    : { method: "POST", credentials: "same-origin",
        headers: { "Content-Type": "application/json", "X-Skins": "1" },
        body: JSON.stringify(body) };
  const r = await fetch(API + path, opts);
  const data = await r.json().catch(() => ({}));
  if (!r.ok) throw new Error(data.error || "Não foi possível falar com o servidor.");
  return data;
}

let toastTimer;
function toast(msg, kind) {
  const t = $("#toast");
  t.textContent = msg;
  t.dataset.kind = kind || "";
  t.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { t.hidden = true; }, kind === "erro" ? 6000 : 4000);
}

// ---------------------------------------------------------------- estado salvo
const sel = () => state.load || { skins: {}, knife: {}, gloves: {}, agents: {}, music: {}, pins: {} };
const savedSkin = (def) => sel().skins?.[teamNum()]?.[def] || null;
const skinOf = (item, p) => item.skins.find((s) => s.p === p) || null;

function currentLook(item) {
  const s = savedSkin(item.def);
  return (s && skinOf(item, s.p)) || item.skins[0];
}

// ---------------------------------------------------------------- conta
function renderAccount() {
  const box = $("#account");
  box.replaceChildren();
  if (!state.me.logged) {
    box.append(el("a", { class: "btn btn-primary", href: API + "login", text: "Entrar com a Steam" }));
    return;
  }
  if (state.me.avatar) box.append(el("img", { src: state.me.avatar, alt: "", width: 40, height: 40 }));
  box.append(
    el("div", { class: "sk-account-name" }, state.me.name, el("small", { text: "Conectado pela Steam" })),
    el("button", { class: "btn", type: "button", text: "Sair", onclick: logout }),
  );
}

async function logout() {
  try { await api("logout", {}); } catch { /* sai mesmo assim */ }
  location.reload();
}

// ---------------------------------------------------------------- blocos
function tile({ img, name, sub, pressed, onclick, label }) {
  return el("button", { class: "sk-tile", type: "button", "aria-pressed": pressed ? "true" : "false",
    "aria-label": label || null, onclick },
    el("span", { class: "sk-tile-img" },
      img ? el("img", { src: img, alt: "", loading: "lazy", decoding: "async", width: 256, height: 192 })
          : el("span", { text: "Padrão do jogo" })),
    el("span", { class: "sk-tile-name", text: name }),
    sub != null ? el("span", { class: "sk-tile-sub", text: sub }) : null,
  );
}

const group = (title, count, ...tiles) =>
  el("div", { class: "sk-group" },
    el("h2", {}, title, count != null ? el("small", { text: String(count) }) : null),
    el("div", { class: "sk-grid" }, tiles));

const empty = (msg) => el("p", { class: "sk-empty", text: msg });

// ---------------------------------------------------------------- abas
function renderArmas() {
  const c = state.cat;
  const q = norm(state.q);
  if (q) {
    const hits = [];
    for (const w of c.weapons) {
      const wn = norm(w.name);
      for (const s of w.skins) {
        if (s.p === 0) continue;
        if (wn.includes(q) || norm(s.n).includes(q)) hits.push([w, s]);
      }
    }
    if (!hits.length) return [empty(`Nenhuma skin encontrada para "${state.q}".`)];
    const shown = hits.slice(0, LIMITE_BUSCA).map(([w, s]) => tile({
      img: s.i, name: s.n, sub: w.name, pressed: savedSkin(w.def)?.p === s.p,
      onclick: () => openDialog("weapon", w, s.p),
    }));
    const out = [group("Resultados", hits.length, shown)];
    if (hits.length > LIMITE_BUSCA) out.push(el("p", { class: "sk-more", text: `Mostrando ${LIMITE_BUSCA} de ${hits.length}. Refine a busca para ver o resto.` }));
    return out;
  }
  return c.categories.map((cat) => {
    const ws = c.weapons.filter((w) => w.cat === cat.id);
    return group(cat.name, null, ws.map((w) => {
      const s = savedSkin(w.def);
      const look = currentLook(w);
      return tile({ img: look.i, name: w.name, sub: s && s.p !== 0 ? look.n : "Sem skin",
        pressed: !!(s && s.p !== 0), onclick: () => openDialog("weapon", w) });
    }));
  });
}

function renderFacas() {
  const chosen = sel().knife?.[teamNum()] || "";
  const q = norm(state.q);
  const list = state.cat.knives.filter((k) => !q || norm(k.name).includes(q) || k.skins.some((s) => norm(s.n).includes(q)));
  const tiles = [];
  if (!q) tiles.push(tile({ img: null, name: "Faca padrão", sub: "A faca normal do time", pressed: !chosen,
    onclick: () => quickSave({ type: "knife", teams: teams(), knife: "" }, "Faca padrão") }));
  for (const k of list) {
    const isOn = chosen === k.id;
    const look = isOn ? currentLook(k) : k.skins[0];
    tiles.push(tile({ img: look.i, name: k.name, sub: isOn ? (look.p ? look.n : "Sem skin") : null,
      pressed: isOn, onclick: () => openDialog("knife", k) }));
  }
  return tiles.length ? [group("Escolha a faca", null, tiles)] : [empty(`Nenhuma faca encontrada para "${state.q}".`)];
}

function renderLuvas() {
  const chosen = Number(sel().gloves?.[teamNum()] || 0);
  const q = norm(state.q);
  const list = state.cat.gloves.filter((g) => !q || norm(g.name).includes(q) || g.skins.some((s) => norm(s.n).includes(q)));
  const tiles = [];
  if (!q) tiles.push(tile({ img: null, name: "Luvas padrão", sub: "As luvas normais do agente", pressed: !chosen,
    onclick: () => quickSave({ type: "glove", teams: teams(), def: 0 }, "Luvas padrão") }));
  for (const g of list) {
    const isOn = chosen === g.def;
    const look = isOn ? currentLook(g) : g.skins[0];
    tiles.push(tile({ img: look.i, name: g.name, sub: isOn ? look.n : `${g.skins.length} modelos`,
      pressed: isOn, onclick: () => openDialog("glove", g) }));
  }
  return tiles.length ? [group("Escolha as luvas", null, tiles)] : [empty(`Nenhuma luva encontrada para "${state.q}".`)];
}

function renderAgentes() {
  const side = state.team;
  const chosen = sel().agents?.[side] || null;
  const q = norm(state.q);
  const list = state.cat.agents[side].filter((a) => !q || norm(a.n).includes(q) || norm(a.f).includes(q));
  const tiles = [];
  if (!q) tiles.push(tile({ img: null, name: "Agente padrão", sub: "O agente normal do mapa", pressed: !chosen,
    onclick: () => quickSave({ type: "agent", side, model: null }, "Agente padrão") }));
  for (const a of list) tiles.push(tile({ img: a.i, name: a.n, sub: a.f, pressed: chosen === a.m,
    onclick: () => quickSave({ type: "agent", side, model: a.m }, a.n) }));
  const note = el("p", { class: "sk-more", text: `Agentes são de um time só. Mostrando os agentes do ${teamName()}; troque o time no topo para ver os outros.` });
  return tiles.length ? [group(`Agentes do ${teamName()}`, null, tiles), note] : [empty(`Nenhum agente encontrado para "${state.q}".`)];
}

function renderLista(kind, items, title, nenhum) {
  const key = kind === "music" ? "music" : "pins";
  const chosen = Number(sel()[key]?.[teamNum()] || 0);
  const q = norm(state.q);
  const list = items.filter((x) => !q || norm(x.n).includes(q));
  const tiles = [];
  if (!q) tiles.push(tile({ img: null, name: nenhum, sub: null, pressed: !chosen,
    onclick: () => quickSave({ type: kind, teams: teams(), id: 0 }, nenhum) }));
  for (const x of list) tiles.push(tile({ img: x.i, name: x.n, sub: null, pressed: chosen === x.id,
    onclick: () => quickSave({ type: kind, teams: teams(), id: x.id }, x.n) }));
  return tiles.length ? [group(title, list.length, tiles)] : [empty(`Nada encontrado para "${state.q}".`)];
}

function render() {
  document.body.dataset.team = state.team;
  for (const b of document.querySelectorAll(".sk-team-btn")) b.setAttribute("aria-pressed", String(b.dataset.team === state.team));
  $("#both-label").textContent = `Salvar também no ${teamName(state.team === "t" ? "ct" : "t")}`;
  for (const b of document.querySelectorAll(".sk-tabs [role=tab]")) b.setAttribute("aria-selected", String(b.dataset.tab === state.tab));
  if (!state.cat) return;
  const c = state.cat;
  const views = {
    armas: renderArmas,
    facas: renderFacas,
    luvas: renderLuvas,
    agentes: renderAgentes,
    musica: () => renderLista("music", c.music, "Kits de música", "Música padrão"),
    broches: () => renderLista("pin", c.pins, "Broches", "Sem broche"),
  };
  $("#content").replaceChildren(...views[state.tab]());
}

// ---------------------------------------------------------------- salvar
function needLogin() {
  if (state.me.logged) return false;
  toast("Entre com a Steam para salvar suas escolhas.", "erro");
  return true;
}

async function reloadLoadout() {
  if (state.me.logged) state.load = await api("loadout");
}

async function quickSave(body, nome) {
  if (needLogin()) return;
  try {
    await api("save", body);
    await reloadLoadout();
    render();
    toast(`${nome} salvo. No jogo, digite !wp para aplicar.`);
  } catch (e) {
    toast(e.message, "erro");
  }
}

// ---------------------------------------------------------------- janela
function wearIndex(w) {
  if (w == null) return 0;
  return w < 0.07 ? 0 : w < 0.15 ? 1 : w < 0.38 ? 2 : w < 0.45 ? 3 : 4;
}

function openDialog(kind, item, paint) {
  const saved = savedSkin(item.def);
  const knifeOn = kind === "knife" && sel().knife?.[teamNum()] === item.id;
  const gloveOn = kind === "glove" && Number(sel().gloves?.[teamNum()] || 0) === item.def;
  const usaSalvo = kind === "weapon" || knifeOn || gloveOn;
  const p = paint ?? (usaSalvo && saved ? saved.p : item.skins[0].p);
  state.dlg = { kind, item, paint: p };

  $("#dlg-title").textContent = item.name;
  $("#dlg-filter").value = "";
  $("#dlg-wear").selectedIndex = wearIndex(usaSalvo && saved ? saved.wear : 0.01);
  $("#dlg-seed").value = usaSalvo && saved ? saved.seed : 0;
  $("#dlg-tag").value = usaSalvo && saved?.tag ? saved.tag : "";
  $("#dlg-st").checked = !!(usaSalvo && saved?.st);
  $("#dlg-settings").dataset.kind = kind;
  const quem = state.both ? "nos dois times" : `só no ${teamName()}`;
  $("#dlg-team").replaceChildren("Salvar ", el("strong", { text: quem }));
  const btn = $("#dlg-save");
  btn.textContent = state.me.logged ? "Salvar" : "Entrar com a Steam para salvar";
  btn.disabled = false;

  renderDialogGrid();
  updatePreview();
  const d = $("#dialog");
  if (!d.open) d.showModal();
  $(`#dlg-grid [aria-pressed="true"]`)?.scrollIntoView({ block: "nearest" });
}

function renderDialogGrid() {
  const { item, paint } = state.dlg;
  const q = norm($("#dlg-filter").value);
  const list = item.skins.filter((s) => !q || norm(s.n).includes(q));
  $("#dlg-grid").replaceChildren(...(list.length ? list.map((s) => tile({
    img: s.i, name: s.p === 0 ? "Sem skin" : s.n, sub: null, pressed: s.p === paint,
    onclick: () => { state.dlg.paint = s.p; renderDialogGrid(); updatePreview(); },
  })) : [empty("Nenhuma skin com esse nome.")]));
}

function updatePreview() {
  const { item, paint } = state.dlg;
  const s = skinOf(item, paint) || item.skins[0];
  const img = $("#dlg-img");
  img.src = s.i;
  img.alt = `${item.name} ${s.n}`;
  $("#dlg-skin").textContent = s.p === 0 ? "Sem skin" : s.n;
}

async function saveDialog() {
  if (!state.me.logged) { location.href = API + "login"; return; }
  const { kind, item, paint } = state.dlg;
  const wear = DESGASTES[$("#dlg-wear").selectedIndex] ?? 0.01;
  const seed = Math.max(0, Math.min(1000, parseInt($("#dlg-seed").value, 10) || 0));
  const btn = $("#dlg-save");
  btn.disabled = true;
  try {
    if (kind === "glove") {
      await api("save", { type: "glove", teams: teams(), def: item.def, paint, wear, seed });
    } else {
      if (kind === "knife") await api("save", { type: "knife", teams: teams(), knife: item.id });
      await api("save", { type: "skin", teams: teams(), def: item.def, paint, wear, seed,
        st: $("#dlg-st").checked, tag: $("#dlg-tag").value });
    }
    await reloadLoadout();
    $("#dialog").close();
    render();
    const s = skinOf(item, paint);
    toast(`${item.name}${s && s.p ? " " + s.n : ""} salvo. No jogo, digite !wp para aplicar.`);
  } catch (e) {
    toast(e.message, "erro");
  } finally {
    btn.disabled = false;
  }
}

// ---------------------------------------------------------------- início
function bind() {
  for (const b of document.querySelectorAll(".sk-team-btn")) b.addEventListener("click", () => { state.team = b.dataset.team; render(); });
  for (const b of document.querySelectorAll(".sk-tabs [role=tab]")) b.addEventListener("click", () => { state.tab = b.dataset.tab; render(); });
  $("#both").checked = state.both; // o navegador pode restaurar a marcação ao recarregar
  $("#both").addEventListener("change", (e) => { state.both = e.target.checked; });
  let t;
  $("#search").addEventListener("input", (e) => { clearTimeout(t); t = setTimeout(() => { state.q = e.target.value.trim(); render(); }, 150); });
  $("#dlg-filter").addEventListener("input", renderDialogGrid);
  $("#dlg-save").addEventListener("click", saveDialog);
  $("#dialog").addEventListener("click", (e) => { if (e.target === e.currentTarget) e.currentTarget.close(); });
}

// Link direto: /skins-beta/#arma-7 abre a AK-47 (vale para facas e luvas também, pelo número da arma).
function abrirPeloLink() {
  const m = /^#arma-(\d+)$/.exec(location.hash);
  if (!m) return;
  const def = Number(m[1]);
  const c = state.cat;
  const w = c.weapons.find((x) => x.def === def);
  const k = c.knives.find((x) => x.def === def);
  const g = c.gloves.find((x) => x.def === def);
  if (w) openDialog("weapon", w); else if (k) openDialog("knife", k); else if (g) openDialog("glove", g);
}

async function start() {
  bind();
  render();
  if (new URLSearchParams(location.search).get("erro") === "login") {
    toast("Não deu para entrar com a Steam. Tente de novo.", "erro");
    history.replaceState(null, "", location.pathname);
  }
  try {
    const [cat, me] = await Promise.all([
      fetch("/skins-beta/catalog.json").then((r) => { if (!r.ok) throw new Error(); return r.json(); }),
      api("me").catch(() => ({ logged: false })),
    ]);
    state.cat = cat;
    state.me = me;
    renderAccount();
    await reloadLoadout().catch(() => { state.me = { logged: false }; renderAccount(); });
    render();
    abrirPeloLink();
  } catch {
    $("#content").replaceChildren(empty("Não foi possível carregar o catálogo. Recarregue a página."));
  }
}

start();
