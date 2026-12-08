-- Pruebas de hiveshock_file.lua (sin dependencias). Desde esta carpeta: lua test_hiveshock_file.lua
local dir = (arg and arg[0] or ""):match("^(.*)[/\\]") or "."
package.path = dir .. "/?.lua;" .. package.path
local H = require("hiveshock_file")

-- JSON: lo que manda HiveShock, con escapes, números y anidados.
local t = H.decode('{"action":"heal","value":48,"x":-1.5e2,"b":true,"n":null,"o":{"a":[1,"}"]},'
  .. '"user":"Jos\\u00E9 \\uD83D\\uDC1D \\u0022q\\u0022 \\\\"}')
assert(t.action == "heal" and t.value == 48 and t.x == -150 and t.b == true and t.n == nil, "campos")
assert(t.o == '{"a":[1,"}"]}', "anidado: " .. tostring(t.o))
assert(t.user == 'José 🐝 "q" \\', "user: " .. t.user)
assert(H.decode("{}") and not H.decode("nope") and not H.decode('{"a":}') and not H.decode('{"a":1'), "inválidos")

-- Lector: ignora lo que ya había, lee líneas completas y deja la línea a medias para después.
local fx_path, ev_path = os.tmpname(), os.tmpname()
local f = io.open(fx_path, "wb"); f:write('{"action":"old"}\n'); f:close()
local hive = H.new(fx_path, ev_path)
assert(#hive:poll() == 0, "lo anterior se ignora")
f = io.open(fx_path, "ab"); f:write('{"action":"a","user":"Ana"}\n{"action":"b"'); f:close()
local list = hive:poll()
assert(#list == 1 and list[1].action == "a" and list[1].user == "Ana", "una línea completa")
f = io.open(fx_path, "ab"); f:write(',"value":2}\n'); f:close()
list = hive:poll()
assert(#list == 1 and list[1].action == "b" and list[1].value == 2, "línea completada")
f = io.open(fx_path, "wb"); f:write('{"action":"c"}\n'); f:close()   -- archivo recreado (más corto)
list = hive:poll()
assert(#list == 1 and list[1].action == "c", "archivo recreado")

-- Eventos: una línea JSON por evento.
f = io.open(ev_path, "wb"); f:close()
assert(hive:send_event("player_death"))
assert(hive:send_event("spawn_queue", { pending = 2, load = 3.5 }))
f = io.open(ev_path, "rb"); local text = f:read("*a"); f:close()
local first, second = text:match("^(.-)\n(.-)\n$")
assert(first == '{"event":"player_death"}', "evento simple: " .. tostring(first))
local ev = H.decode(second)
assert(ev.event == "spawn_queue" and ev.pending == 2 and ev.load == 3.5, "evento con campos")

os.remove(fx_path); os.remove(ev_path)
print("hiveshock_file.lua: OK (" .. _VERSION .. (jit and (", " .. jit.version) or "") .. ")")
