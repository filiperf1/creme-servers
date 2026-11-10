<?php
// API da página /skins-beta/ (Crème de la Crème).
// Login pela Steam (OpenID 2.0) e leitura/gravação das escolhas no banco do plugin WeaponPaints.
// Rotas (nginx manda tudo de /skins-beta/api/ para este arquivo):
//   GET  login      -> redireciona para a Steam
//   GET  callback   -> volta da Steam, valida e cria a sessão
//   POST logout
//   GET  me         -> { logged, steamid, name, avatar }
//   GET  loadout    -> escolhas salvas do jogador
//   POST save       -> grava uma escolha (JSON); tudo é validado contra o catalog.json
declare(strict_types=1);

require __DIR__ . '/config.php';

const BASE      = 'https://mongrol.qzz.io';
const PAGE      = BASE . '/skins-beta/';
const RETURN_TO = BASE . '/skins-beta/api/callback';
const STEAM_OP  = 'https://steamcommunity.com/openid/login';
const CATALOG   = '/srv/hub/public/skins-beta/catalog.json';
const TEAMS     = [2, 3]; // 2 = TR, 3 = CT (padrão do plugin)

session_name('cc_skins');
session_start();

$route = trim((string) parse_url($_SERVER['REQUEST_URI'] ?? '', PHP_URL_PATH), '/');
$route = preg_replace('#^skins-beta/api/?#', '', $route);
$method = $_SERVER['REQUEST_METHOD'] ?? 'GET';

try {
    match ([$method, $route]) {
        ['GET', 'login']     => login(),
        ['GET', 'callback']  => callback(),
        ['POST', 'logout']   => logout(),
        ['GET', 'me']        => me(),
        ['GET', 'loadout']   => loadout(),
        ['POST', 'save']     => save(),
        default              => fail(404, 'Rota inexistente'),
    };
} catch (Throwable $e) {
    error_log('skins-beta: ' . $e->getMessage());
    fail(500, 'Erro interno. Tente de novo.');
}

// ---------------------------------------------------------------- utilidades
function json_out(mixed $data, int $code = 200): never
{
    http_response_code($code);
    header('Content-Type: application/json; charset=utf-8');
    header('Cache-Control: no-store');
    echo json_encode($data, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);
    exit;
}

function fail(int $code, string $msg): never
{
    json_out(['error' => $msg], $code);
}

function db(): PDO
{
    static $pdo = null;
    return $pdo ??= new PDO(
        'mysql:host=' . DB_HOST . ';port=' . DB_PORT . ';dbname=' . DB_NAME . ';charset=utf8mb4',
        DB_USER, DB_PASS,
        [PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION, PDO::ATTR_EMULATE_PREPARES => false]
    );
}

function steamid(): string
{
    $id = $_SESSION['steamid'] ?? null;
    if (!is_string($id) || !preg_match('/^7656\d{13}$/', $id)) {
        fail(401, 'Entre com a Steam primeiro.');
    }
    return $id;
}

// Escritas: só JSON vindo do próprio site (bloqueia formulários de outros sites).
function require_same_origin(): void
{
    $origin = $_SERVER['HTTP_ORIGIN'] ?? '';
    if ($origin !== '' && $origin !== BASE) fail(403, 'Origem inválida.');
    if (($_SERVER['HTTP_X_SKINS'] ?? '') !== '1') fail(403, 'Requisição inválida.');
    if (!str_starts_with($_SERVER['CONTENT_TYPE'] ?? '', 'application/json')) fail(415, 'Use JSON.');
}

function catalog(): array
{
    static $c = null;
    return $c ??= json_decode((string) file_get_contents(CATALOG), true, 512, JSON_THROW_ON_ERROR);
}

function http_get(string $url): ?string
{
    $ctx = stream_context_create(['http' => ['timeout' => 8, 'ignore_errors' => true]]);
    $r = @file_get_contents($url, false, $ctx);
    return $r === false ? null : $r;
}

// ---------------------------------------------------------------- login Steam
function login(): never
{
    $params = [
        'openid.ns'         => 'http://specs.openid.net/auth/2.0',
        'openid.mode'       => 'checkid_setup',
        'openid.return_to'  => RETURN_TO,
        'openid.realm'      => BASE,
        'openid.identity'   => 'http://specs.openid.net/auth/2.0/identifier_select',
        'openid.claimed_id' => 'http://specs.openid.net/auth/2.0/identifier_select',
    ];
    header('Location: ' . STEAM_OP . '?' . http_build_query($params));
    exit;
}

function callback(): never
{
    // O PHP troca "." por "_" nos nomes de $_GET; lê a query crua para manter "openid.*".
    $q = [];
    foreach (explode('&', $_SERVER['QUERY_STRING'] ?? '') as $pair) {
        if ($pair === '') continue;
        [$k, $v] = array_pad(explode('=', $pair, 2), 2, '');
        $q[urldecode($k)] = urldecode($v);
    }
    $ok = ($q['openid.mode'] ?? '') === 'id_res'
        && ($q['openid.op_endpoint'] ?? '') === STEAM_OP
        && ($q['openid.return_to'] ?? '') === RETURN_TO
        && preg_match('#^https://steamcommunity\.com/openid/id/(7656\d{13})$#', $q['openid.claimed_id'] ?? '', $m);
    $signed = explode(',', $q['openid.signed'] ?? '');
    $ok = $ok && in_array('claimed_id', $signed, true) && in_array('return_to', $signed, true);

    if ($ok) {
        // Confirma a assinatura com a própria Steam.
        $check = array_filter($q, fn($k) => str_starts_with($k, 'openid.'), ARRAY_FILTER_USE_KEY);
        $check['openid.mode'] = 'check_authentication';
        $ctx = stream_context_create(['http' => [
            'method' => 'POST', 'timeout' => 8,
            'header' => "Content-Type: application/x-www-form-urlencoded\r\n",
            'content' => http_build_query($check),
        ]]);
        $resp = @file_get_contents(STEAM_OP, false, $ctx);
        $ok = is_string($resp) && preg_match('/^is_valid\s*:\s*true$/m', $resp);
    }
    if (!$ok) {
        header('Location: ' . PAGE . '?erro=login');
        exit;
    }

    session_regenerate_id(true);
    $_SESSION = ['steamid' => $m[1]];
    $sum = http_get('https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v0002/?key='
        . urlencode(STEAM_API_KEY) . '&steamids=' . $m[1]);
    $p = $sum ? (json_decode($sum, true)['response']['players'][0] ?? []) : [];
    $_SESSION['name'] = mb_substr((string) ($p['personaname'] ?? 'Jogador'), 0, 64);
    $avatar = (string) ($p['avatarmedium'] ?? '');
    $_SESSION['avatar'] = preg_match('#^https://avatars\.(steamstatic|akamai\.steamstatic|fastly\.steamstatic)\.com/#', $avatar) ? $avatar : '';
    header('Location: ' . PAGE);
    exit;
}

function logout(): never
{
    require_same_origin();
    $_SESSION = [];
    session_destroy();
    json_out(['ok' => true]);
}

function me(): never
{
    if (!isset($_SESSION['steamid'])) json_out(['logged' => false]);
    json_out(['logged' => true, 'steamid' => $_SESSION['steamid'],
        'name' => $_SESSION['name'] ?? 'Jogador', 'avatar' => $_SESSION['avatar'] ?? '']);
}

// ---------------------------------------------------------------- leitura
function loadout(): never
{
    $sid = steamid();
    $out = ['skins' => ['2' => new stdClass(), '3' => new stdClass()], 'knife' => new stdClass(),
        'gloves' => new stdClass(), 'agents' => ['t' => null, 'ct' => null], 'music' => new stdClass(), 'pins' => new stdClass()];

    $st = db()->prepare('SELECT weapon_team, weapon_defindex, weapon_paint_id, weapon_wear, weapon_seed, weapon_nametag, weapon_stattrak
                         FROM wp_player_skins WHERE steamid = ?');
    $st->execute([$sid]);
    $skins = ['2' => [], '3' => []];
    foreach ($st as $r) {
        $t = (string) $r['weapon_team'];
        if (!isset($skins[$t])) continue;
        $skins[$t][(string) $r['weapon_defindex']] = [
            'p' => (int) $r['weapon_paint_id'], 'wear' => round((float) $r['weapon_wear'], 4),
            'seed' => (int) $r['weapon_seed'], 'tag' => $r['weapon_nametag'], 'st' => (int) $r['weapon_stattrak'],
        ];
    }
    foreach ($skins as $t => $v) if ($v) $out['skins'][$t] = $v;

    foreach ([['wp_player_knife', 'knife', 'knife'], ['wp_player_gloves', 'gloves', 'weapon_defindex'],
              ['wp_player_music', 'music', 'music_id'], ['wp_player_pins', 'pins', 'id']] as [$tab, $key, $col]) {
        $st = db()->prepare("SELECT weapon_team, $col AS v FROM $tab WHERE steamid = ?");
        $st->execute([$sid]);
        $m = [];
        foreach ($st as $r) $m[(string) $r['weapon_team']] = is_numeric($r['v']) ? (int) $r['v'] : $r['v'];
        if ($m) $out[$key] = $m;
    }
    $st = db()->prepare('SELECT agent_t, agent_ct FROM wp_player_agents WHERE steamid = ?');
    $st->execute([$sid]);
    if ($r = $st->fetch()) $out['agents'] = ['t' => $r['agent_t'], 'ct' => $r['agent_ct']];
    json_out($out);
}

// ---------------------------------------------------------------- gravação
function teams(array $in): array
{
    $t = array_values(array_unique(array_map('intval', (array) ($in['teams'] ?? []))));
    if (!$t || array_diff($t, TEAMS)) fail(400, 'Time inválido.');
    return $t;
}

function find_item(array $list, int $def): ?array
{
    foreach ($list as $it) if ((int) $it['def'] === $def) return $it;
    return null;
}

function has_paint(array $item, int $paint): bool
{
    foreach ($item['skins'] as $s) if ((int) $s['p'] === $paint) return true;
    return false;
}

function upsert_skin(string $sid, int $team, int $def, int $paint, float $wear, int $seed, ?string $tag, int $st): void
{
    db()->prepare('INSERT INTO wp_player_skins (steamid, weapon_team, weapon_defindex, weapon_paint_id, weapon_wear, weapon_seed, weapon_nametag, weapon_stattrak)
                   VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                   ON DUPLICATE KEY UPDATE weapon_paint_id = VALUES(weapon_paint_id), weapon_wear = VALUES(weapon_wear),
                     weapon_seed = VALUES(weapon_seed), weapon_nametag = VALUES(weapon_nametag), weapon_stattrak = VALUES(weapon_stattrak)')
        ->execute([$sid, $team, $def, $paint, $wear, $seed, $tag, $st]);
}

function save(): never
{
    require_same_origin();
    $sid = steamid();
    $in = json_decode((string) file_get_contents('php://input'), true);
    if (!is_array($in)) fail(400, 'JSON inválido.');
    $c = catalog();
    $type = (string) ($in['type'] ?? '');

    $wear = max(0.0, min(1.0, (float) ($in['wear'] ?? 0.0)));
    $seed = max(0, min(1000, (int) ($in['seed'] ?? 0)));

    switch ($type) {
        case 'skin': {
            $def = (int) ($in['def'] ?? -1);
            $paint = (int) ($in['paint'] ?? -1);
            $item = find_item($c['weapons'], $def) ?? find_item($c['knives'], $def);
            if (!$item || !has_paint($item, $paint)) fail(400, 'Skin inválida.');
            $tag = trim((string) ($in['tag'] ?? ''));
            $tag = $tag === '' ? null : mb_substr(preg_replace('/[\x00-\x1F\x7F]/u', '', $tag), 0, 20);
            $st = !empty($in['st']) ? 1 : 0;
            foreach (teams($in) as $t) upsert_skin($sid, $t, $def, $paint, $wear, $seed, $tag, $st);
            break;
        }
        case 'knife': {
            $knife = (string) ($in['knife'] ?? '');
            if ($knife === '') {
                foreach (teams($in) as $t) db()->prepare('DELETE FROM wp_player_knife WHERE steamid = ? AND weapon_team = ?')->execute([$sid, $t]);
                break;
            }
            $ok = false;
            foreach ($c['knives'] as $k) if ($k['id'] === $knife) $ok = true;
            if (!$ok) fail(400, 'Faca inválida.');
            foreach (teams($in) as $t)
                db()->prepare('INSERT INTO wp_player_knife (steamid, weapon_team, knife) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE knife = VALUES(knife)')
                    ->execute([$sid, $t, $knife]);
            break;
        }
        case 'glove': {
            $def = (int) ($in['def'] ?? 0);
            if ($def === 0) {
                foreach (teams($in) as $t) db()->prepare('DELETE FROM wp_player_gloves WHERE steamid = ? AND weapon_team = ?')->execute([$sid, $t]);
                break;
            }
            $paint = (int) ($in['paint'] ?? -1);
            $item = find_item($c['gloves'], $def);
            if (!$item || !has_paint($item, $paint)) fail(400, 'Luva inválida.');
            foreach (teams($in) as $t) {
                db()->prepare('INSERT INTO wp_player_gloves (steamid, weapon_team, weapon_defindex) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE weapon_defindex = VALUES(weapon_defindex)')
                    ->execute([$sid, $t, $def]);
                upsert_skin($sid, $t, $def, $paint, $wear, $seed, null, 0);
            }
            break;
        }
        case 'agent': {
            $side = ($in['side'] ?? '') === 't' ? 't' : (($in['side'] ?? '') === 'ct' ? 'ct' : fail(400, 'Lado inválido.'));
            $model = $in['model'] ?? null;
            if ($model !== null) {
                $ok = false;
                foreach ($c['agents'][$side] as $a) if ($a['m'] === $model) $ok = true;
                if (!$ok) fail(400, 'Agente inválido.');
            }
            $col = $side === 't' ? 'agent_t' : 'agent_ct';
            db()->prepare("INSERT INTO wp_player_agents (steamid, $col) VALUES (?, ?) ON DUPLICATE KEY UPDATE $col = VALUES($col)")
                ->execute([$sid, $model]);
            break;
        }
        case 'music':
        case 'pin': {
            [$tab, $col, $list] = $type === 'music' ? ['wp_player_music', 'music_id', $c['music']] : ['wp_player_pins', 'id', $c['pins']];
            $id = (int) ($in['id'] ?? 0);
            if ($id === 0) {
                foreach (teams($in) as $t) db()->prepare("DELETE FROM $tab WHERE steamid = ? AND weapon_team = ?")->execute([$sid, $t]);
                break;
            }
            $ok = false;
            foreach ($list as $x) if ((int) $x['id'] === $id) $ok = true;
            if (!$ok) fail(400, 'Item inválido.');
            foreach (teams($in) as $t)
                db()->prepare("INSERT INTO $tab (steamid, weapon_team, $col) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE $col = VALUES($col)")
                    ->execute([$sid, $t, $id]);
            break;
        }
        default:
            fail(400, 'Tipo inválido.');
    }
    json_out(['ok' => true]);
}
