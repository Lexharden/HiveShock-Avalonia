#!/usr/bin/env python3
"""Herramienta del SDK de HiveShock. Solo necesita Python 3.8+ (sin instalar nada).

  python3 hiveshock.py game                    hace de juego: muestra los efectos que manda HiveShock
  python3 hiveshock.py relay --events ev.jsonl  puente por archivo para mods sin sockets (Lua, emuladores…)
  python3 hiveshock.py fire heal --user Ana    pide a HiveShock un efecto del perfil activo (puerto de pruebas)
  python3 hiveshock.py event player_death      manda un evento a HiveShock como si fuera el juego
  python3 hiveshock.py check ruta/al/perfil    revisa profile.json, effects.json y gifts.json

Protocolo: sdk/PROTOCOL.md. Perfiles: sdk/PROFILES.md.
"""

import argparse
import datetime
import json
import os
import re
import socket
import sys

GAME_PORT = 43000
TEST_PORT = 43001
EVENT_PORT = 43002


# ── game / relay ─────────────────────────────────────────────────────────────────────────────────

def open_server(host, port):
    server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    try:
        server.bind((host, port))
    except OSError as ex:
        sys.exit(f"No se pudo abrir {host}:{port} ({ex}). ¿Hay un juego con HiveShock abierto?")
    server.listen(16)
    return server


def receive_lines(server):
    """Acepta las conexiones de HiveShock y devuelve cada línea recibida (una conexión por efecto)."""
    while True:
        conn, addr = server.accept()
        with conn:
            conn.settimeout(5)
            data = b""
            try:
                while b"\n" not in data:
                    chunk = conn.recv(4096)
                    if not chunk:
                        break
                    data += chunk
            except socket.timeout:
                print(f"  ! {addr[0]} no mandó una línea completa en 5 s")
        for line in data.decode("utf-8", errors="replace").splitlines():
            if line.strip():
                yield line.strip()


def describe(line):
    try:
        msg = json.loads(line)
    except ValueError as ex:
        return f"JSON inválido ({ex}): {line!r}"
    if not isinstance(msg, dict):
        return line
    extra = {k: v for k, v in msg.items() if k not in ("action", "user")}
    who = f" ← {msg['user']}" if msg.get("user") else ""
    return f"{msg.get('action', '?')}{who}  {json.dumps(extra, ensure_ascii=False) if extra else ''}"


def now():
    return datetime.datetime.now().strftime("%H:%M:%S")


def cmd_game(args):
    host = "0.0.0.0" if args.lan else "127.0.0.1"
    server = open_server(host, args.port)
    print(f"Juego de prueba escuchando en {host}:{args.port}. Conecta HiveShock y lanza efectos (Ctrl+C para salir).")
    count = 0
    try:
        for line in receive_lines(server):
            count += 1
            print(f"{now()} #{count} {describe(line)}")
            if args.raw:
                print(f"         {line}")
    except KeyboardInterrupt:
        print(f"\n{count} efecto(s) recibidos.")
    finally:
        server.close()


def forward_events(path, port, stop):
    """Sigue el archivo de eventos (como tail -f) y manda cada línea nueva a HiveShock."""
    offset = os.path.getsize(path) if os.path.exists(path) else 0  # lo que ya había no se reenvía
    pending = b""
    conn = None
    while not stop.is_set():
        try:
            size = os.path.getsize(path) if os.path.exists(path) else 0
            if size < offset:  # el mod vació o recreó el archivo
                offset, pending = 0, b""
            if size > offset:
                with open(path, "rb") as f:
                    f.seek(offset)
                    chunk = f.read(size - offset)
                offset += len(chunk)
                pending += chunk
            while b"\n" in pending:
                raw, pending = pending.split(b"\n", 1)
                line = raw.decode("utf-8", errors="replace").strip()
                if not line:
                    continue
                for attempt in range(2):
                    try:
                        if conn is None:
                            conn = socket.create_connection(("127.0.0.1", port), timeout=2)
                        conn.sendall((line + "\n").encode("utf-8"))
                        print(f"{now()} evento → HiveShock: {line}")
                        break
                    except OSError:
                        if conn:
                            conn.close()
                        conn = None
                        if attempt:
                            print(f"{now()} ! HiveShock no recibe eventos (¿está conectado?). Descartado: {line}")
        except OSError as ex:
            print(f"{now()} ! no se pudo leer {path}: {ex}")
        stop.wait(0.1)
    if conn:
        conn.close()


def cmd_relay(args):
    import threading

    host = "0.0.0.0" if args.lan else "127.0.0.1"
    out_path = os.path.abspath(args.out)
    if args.fresh or not os.path.exists(out_path):
        open(out_path, "w", encoding="utf-8").close()
    server = open_server(host, args.port)
    print(f"Puente por archivo: efectos de {host}:{args.port} → {out_path}")
    stop = threading.Event()
    if args.events:
        events_path = os.path.abspath(args.events)
        if not os.path.exists(events_path):
            open(events_path, "w", encoding="utf-8").close()
        print(f"                    eventos de {events_path} → 127.0.0.1:{args.event_port}")
        threading.Thread(target=forward_events, args=(events_path, args.event_port, stop), daemon=True).start()
    print("Deja esta ventana abierta mientras juegas (Ctrl+C para salir).")
    count = 0
    try:
        for line in receive_lines(server):
            try:
                json.loads(line)
            except ValueError:
                print(f"{now()} ! línea que no es JSON, no se escribe: {line!r}")
                continue
            # Una línea completa por efecto y en una sola escritura: el mod nunca ve medio efecto si solo procesa
            # hasta el último salto de línea.
            with open(out_path, "a", encoding="utf-8", newline="\n") as f:
                f.write(line + "\n")
            count += 1
            print(f"{now()} #{count} {describe(line)}")
    except KeyboardInterrupt:
        print(f"\n{count} efecto(s) escritos en {out_path}.")
    finally:
        stop.set()
        server.close()


# ── fire / event ─────────────────────────────────────────────────────────────────────────────────

def cmd_fire(args):
    payload = {"code": args.effect, "id": 1}
    if args.user:
        payload["viewer"] = args.user
    try:
        with socket.create_connection(("127.0.0.1", args.port), timeout=3) as s:
            s.sendall((json.dumps(payload) + "\n").encode("utf-8"))
            reply = b""
            while b"\0" not in reply:
                chunk = s.recv(1024)
                if not chunk:
                    break
                reply += chunk
    except OSError as ex:
        sys.exit(f"HiveShock no responde en 127.0.0.1:{args.port} ({ex}). Ábrelo y pulsa Conectar.")
    try:
        status = json.loads(reply.split(b"\0")[0].decode("utf-8")).get("status")
    except ValueError:
        status = None
    if status == 0:
        print(f"OK: «{args.effect}» en cola. Míralo en la actividad de HiveShock.")
    elif status == 1:
        sys.exit(f"HiveShock no conoce «{args.effect}» en el perfil activo (o falló al encolarlo).")
    else:
        sys.exit(f"Respuesta inesperada: {reply!r}")


def parse_value(text):
    try:
        return json.loads(text)
    except ValueError:
        return text


def cmd_event(args):
    msg = {"event": args.name}
    for pair in args.fields:
        if "=" not in pair:
            sys.exit(f"Campo «{pair}»: usa clave=valor (p. ej. pending=3).")
        key, value = pair.split("=", 1)
        msg[key] = parse_value(value)
    try:
        with socket.create_connection(("127.0.0.1", args.port), timeout=3) as s:
            s.sendall((json.dumps(msg) + "\n").encode("utf-8"))
    except OSError as ex:
        sys.exit(f"HiveShock no escucha eventos en 127.0.0.1:{args.port} ({ex}). Ábrelo y pulsa Conectar.")
    print(f"Enviado: {json.dumps(msg, ensure_ascii=False)}")


# ── check ────────────────────────────────────────────────────────────────────────────────────────

class Report:
    def __init__(self):
        self.errors = []
        self.warnings = []

    def error(self, where, text):
        self.errors.append(f"{where}: {text}")

    def warn(self, where, text):
        self.warnings.append(f"{where}: {text}")


def load_json(path, report):
    name = os.path.basename(path)
    if not os.path.isfile(path):
        report.error(name, "no existe (los tres archivos son obligatorios)")
        return None
    try:
        with open(path, encoding="utf-8-sig") as f:
            text = f.read()
    except UnicodeDecodeError:
        report.error(name, "no está en UTF-8")
        return None
    # HiveShock admite comentarios // y comas finales; quítalos de forma sencilla para poder leerlo aquí.
    cleaned = re.sub(r'("(?:\\.|[^"\\])*")|//[^\n]*|/\*.*?\*/', lambda m: m.group(1) or "", text, flags=re.S)
    cleaned = re.sub(r",(\s*[}\]])", r"\1", cleaned)
    try:
        data = json.loads(cleaned)
    except ValueError as ex:
        report.error(name, f"JSON inválido: {ex}")
        return None
    if not isinstance(data, dict):
        report.error(name, "debe ser un objeto { … }")
        return None
    return data


def is_number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def check_effects(effects, r):
    ids = {}
    actions = set()
    for eid, eff in effects.items():
        if eid.startswith("_"):
            continue
        where = f"effects.json › {eid}"
        ids[eid] = eff.get("action") if isinstance(eff, dict) else None
        if not isinstance(eff, dict):
            r.error(where, "debe ser un objeto con al menos «action»")
            continue
        action = eff.get("action")
        if not isinstance(action, str) or not action.strip():
            r.error(where, "falta «action» (texto): es lo que el juego usa para saber qué hacer")
        else:
            actions.add(action)
        if "user" in eff:
            r.error(where, "«user» está reservado: HiveShock pone ahí el nombre del espectador")
        for key, value in eff.items():
            if key.startswith("_"):
                continue
            if isinstance(value, (dict, list)) or value is None:
                r.warn(where, f"«{key}» es {type(value).__name__}: usa números, textos o booleanos")
        params = eff.get("_params")
        if params is None:
            continue
        if not isinstance(params, dict):
            r.error(where, "«_params» debe ser un objeto")
            continue
        for key, p in params.items():
            pw = f"{where} › _params › {key}"
            if not isinstance(p, dict):
                r.error(pw, "debe ser un objeto")
                continue
            if key not in eff:
                r.error(pw, f"el efecto no tiene el campo «{key}»: añade un valor por defecto")
            elif not is_number(eff[key]):
                r.warn(pw, f"«{key}» no es un número: la app solo ajusta números (déjalo fijo, sin _params)")
            lo, hi = p.get("min", 0), p.get("max", 100)
            step, scale = p.get("step", 1), p.get("scale", 1)
            for name, value in (("min", lo), ("max", hi), ("step", step), ("scale", scale)):
                if not is_number(value):
                    r.error(pw, f"«{name}» debe ser un número")
                    break
            else:
                if lo > hi:
                    r.error(pw, f"min ({lo}) es mayor que max ({hi})")
                if step <= 0 or scale <= 0:
                    r.error(pw, "step y scale deben ser mayores que 0")
                if key in eff and is_number(eff[key]):
                    ui = eff[key] / scale
                    if not lo <= ui <= hi:
                        r.warn(pw, f"el valor por defecto ({eff[key]}" + (f" = {ui:g} en la app" if scale != 1 else "") + f") está fuera de {lo}–{hi}")
    if not ids:
        r.error("effects.json", "no tiene ningún efecto")
    return ids, actions


def check_profile(profile, folder, ids, actions, r):
    pid = profile.get("id") or os.path.basename(os.path.normpath(folder))
    if not re.fullmatch(r"[a-z0-9][a-z0-9-]*", pid):
        r.error("profile.json › id", f"«{pid}»: usa minúsculas, números y guiones")
    if not profile.get("displayName"):
        r.warn("profile.json › displayName", "sin nombre visible: se verá el id")
    proto = profile.get("protocol", "json-line")
    if proto != "json-line":
        r.error("profile.json › protocol", f"«{proto}»: el único protocolo es «json-line»")
    ports = {}
    for key, default in (("gamePort", GAME_PORT), ("testPort", TEST_PORT), ("eventPort", EVENT_PORT)):
        value = profile.get(key, default)
        if not isinstance(value, int) or isinstance(value, bool) or not 0 < value < 65536:
            r.error(f"profile.json › {key}", f"«{value}» no es un puerto válido")
            continue
        if value in ports:
            r.error(f"profile.json › {key}", f"repite el puerto {value} de {ports[value]}")
        ports[value] = key
    for key in ("enemyEffects", "singletonEffects"):
        for eid in profile.get(key, []) or []:
            if eid not in ids:
                r.warn(f"profile.json › {key}", f"«{eid}» no existe en effects.json")
    labels = profile.get("labels", {}) or {}
    for key in labels:
        if key not in ids and key not in actions:
            r.warn("profile.json › labels", f"«{key}» no es un id ni una action de effects.json")
    # La app busca el nombre primero por action y luego por id.
    unlabeled = sorted(i for i, action in ids.items() if i not in labels and action not in labels)
    if unlabeled:
        r.warn("profile.json › labels", f"{len(unlabeled)} efecto(s) sin nombre visible: {', '.join(unlabeled[:8])}"
               + ("…" if len(unlabeled) > 8 else ""))


def trigger_effects(rule):
    if not isinstance(rule, dict):
        return []
    found = []
    if isinstance(rule.get("effects"), list):
        for step in rule["effects"]:
            if isinstance(step, str):
                found.append(step)
            elif isinstance(step, dict):
                found.append(step.get("effect") or step.get("action") or "")
    elif rule.get("effect"):
        found.append(rule["effect"])
    return found


def check_gifts(gifts, ids, r):
    refs = []
    for i, rule in enumerate(gifts.get("gifts", []) or []):
        name = (rule.get("gift") or rule.get("id")) if isinstance(rule, dict) else None
        name = name or f"#{i + 1}"
        refs += [(f"gifts.json › gifts › {name}", e) for e in trigger_effects(rule)]
    for i, rule in enumerate(gifts.get("giftsByDiamonds", []) or []):
        refs += [(f"gifts.json › giftsByDiamonds › #{i + 1}", e) for e in trigger_effects(rule)]
    for key in ("likes", "follow", "share"):
        refs += [(f"gifts.json › {key}", e) for e in trigger_effects(gifts.get(key))]
    chat = gifts.get("chat") or {}
    for command, effect in (chat.get("commands") or {}).items():
        refs.append((f"gifts.json › chat › {command}", effect))
    for where, effect in refs:
        if effect and effect not in ids:
            r.error(where, f"el efecto «{effect}» no existe en effects.json")


def check_schemas(docs, r):
    """Valida con los esquemas de sdk/schemas si está instalado jsonschema. Devuelve False si no se pudo."""
    try:
        from jsonschema import Draft202012Validator
    except ImportError:
        return False
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "schemas")
    for kind, data in docs.items():
        path = os.path.join(folder, f"{kind}.schema.json")
        if data is None or not os.path.isfile(path):
            continue
        with open(path, encoding="utf-8") as f:
            validator = Draft202012Validator(json.load(f))
        for err in validator.iter_errors(data):
            where = " › ".join(str(p) for p in err.absolute_path)
            r.error(f"{kind}.json{' › ' + where if where else ''}", f"esquema: {err.message}")
    return True


def cmd_check(args):
    folder = args.folder
    if not os.path.isdir(folder):
        sys.exit(f"No existe la carpeta {folder}")
    r = Report()
    profile = load_json(os.path.join(folder, "profile.json"), r)
    effects = load_json(os.path.join(folder, "effects.json"), r)
    gifts = load_json(os.path.join(folder, "gifts.json"), r)
    ids, actions = check_effects(effects, r) if effects is not None else ({}, set())
    if profile is not None and effects is not None:
        check_profile(profile, folder, ids, actions, r)
    if gifts is not None and effects is not None:
        check_gifts(gifts, ids, r)
    schemas = check_schemas({"profile": profile, "effects": effects, "gifts": gifts}, r)

    for line in r.errors:
        print(f"ERROR  {line}")
    for line in r.warnings:
        print(f"aviso  {line}")
    if r.errors:
        print(f"\n{len(r.errors)} error(es), {len(r.warnings)} aviso(s). HiveShock podría no cargar el perfil.")
        sys.exit(1)
    print(f"{'✔' if not r.warnings else '~'} {len(ids)} efectos, {len(r.warnings)} aviso(s). El perfil se puede usar."
          + ("" if schemas else " (Para validar también con los esquemas: pip install jsonschema)"))


# ── main ─────────────────────────────────────────────────────────────────────────────────────────

def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    ap = argparse.ArgumentParser(description="Herramienta del SDK de HiveShock.")
    sub = ap.add_subparsers(dest="command", required=True)

    g = sub.add_parser("game", help="hace de juego: muestra los efectos que llegan")
    g.add_argument("--port", type=int, default=GAME_PORT)
    g.add_argument("--lan", action="store_true", help="escuchar también en la red local (0.0.0.0)")
    g.add_argument("--raw", action="store_true", help="mostrar además la línea JSON tal cual llega")
    g.set_defaults(func=cmd_game)

    rl = sub.add_parser("relay", help="puente por archivo, para mods sin sockets (Lua, scripts de emulador…)")
    rl.add_argument("--out", default="hiveshock_efectos.jsonl", help="archivo donde se escribe cada efecto (una línea JSON)")
    rl.add_argument("--events", help="archivo que escribe el mod con sus eventos (una línea JSON cada uno)")
    rl.add_argument("--fresh", action="store_true", help="vaciar el archivo de efectos al empezar")
    rl.add_argument("--port", type=int, default=GAME_PORT)
    rl.add_argument("--event-port", type=int, default=EVENT_PORT)
    rl.add_argument("--lan", action="store_true", help="aceptar efectos de otros equipos (0.0.0.0)")
    rl.set_defaults(func=cmd_relay)

    f = sub.add_parser("fire", help="pide a HiveShock un efecto del perfil activo")
    f.add_argument("effect", help="id del efecto (clave de effects.json)")
    f.add_argument("--user", help="nombre del espectador")
    f.add_argument("--port", type=int, default=TEST_PORT)
    f.set_defaults(func=cmd_fire)

    e = sub.add_parser("event", help="manda un evento a HiveShock como si fuera el juego")
    e.add_argument("name", help="p. ej. player_death, deaths_reset, spawn_queue")
    e.add_argument("fields", nargs="*", help="campos extra: clave=valor (pending=3 action=spawn)")
    e.add_argument("--port", type=int, default=EVENT_PORT)
    e.set_defaults(func=cmd_event)

    c = sub.add_parser("check", help="revisa una carpeta de perfil")
    c.add_argument("folder")
    c.set_defaults(func=cmd_check)

    args = ap.parse_args()
    args.func(args)


if __name__ == "__main__":
    main()
