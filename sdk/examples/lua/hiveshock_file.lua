-- HiveShock SDK — lector de efectos por archivo, para mods en Lua sin sockets (UE4SS, scripts de emulador, LÖVE…).
-- Funciona con Lua 5.1 a 5.4 y LuaJIT. Sin dependencias. Licencia: MIT.
--
-- Necesita el puente de la herramienta del SDK abierto mientras se juega:
--   python3 hiveshock.py relay --out hiveshock_efectos.jsonl --events hiveshock_eventos.jsonl
-- El puente recibe los efectos de HiveShock y los escribe en un archivo, una línea JSON por efecto; este módulo lee
-- las líneas nuevas. Los eventos van al revés: este módulo los escribe y el puente se los pasa a HiveShock.
--
-- Uso:
--   local HiveShock = require("hiveshock_file")
--   local hive = HiveShock.new("C:/ruta/hiveshock_efectos.jsonl", "C:/ruta/hiveshock_eventos.jsonl")
--
--   -- Cada frame (o cada pocos), cuando el jugador pueda recibir efectos:
--   for _, fx in ipairs(hive:poll()) do
--     if fx.action == "heal" then curar(fx.value or 1)
--     else hive:send_event("effect_rejected", { action = fx.action }) end
--   end
--
--   hive:send_event("player_death")   -- al morir
--
-- Los efectos que ya estaban en el archivo al empezar se ignoran (hive:poll() solo devuelve los nuevos).
-- Para leerlos también, crea el lector con HiveShock.new(ruta, eventos, { from_start = true }).

local M = {}
M.__index = M

-- ── JSON mínimo (un objeto de un nivel, que es lo que manda HiveShock) ─────────────────────────────

local function utf8_char(cp)
  if cp < 0x80 then return string.char(cp) end
  if cp < 0x800 then
    return string.char(0xC0 + math.floor(cp / 0x40), 0x80 + cp % 0x40)
  end
  if cp < 0x10000 then
    return string.char(0xE0 + math.floor(cp / 0x1000), 0x80 + math.floor(cp / 0x40) % 0x40, 0x80 + cp % 0x40)
  end
  return string.char(0xF0 + math.floor(cp / 0x40000), 0x80 + math.floor(cp / 0x1000) % 0x40,
    0x80 + math.floor(cp / 0x40) % 0x40, 0x80 + cp % 0x40)
end

local escapes = { n = "\n", t = "\t", r = "\r", b = "\b", f = "\f", ['"'] = '"', ["\\"] = "\\", ["/"] = "/" }

local function read_string(s, i)
  -- s:sub(i, i) == '"'
  local out, n = {}, 0
  i = i + 1
  while true do
    local c = s:sub(i, i)
    if c == "" then return nil end
    if c == '"' then return table.concat(out), i + 1 end
    if c ~= "\\" then
      n = n + 1; out[n] = c; i = i + 1
    else
      local e = s:sub(i + 1, i + 1)
      if e == "u" then
        local cp = tonumber(s:sub(i + 2, i + 5), 16)
        if not cp then return nil end
        i = i + 6
        if cp >= 0xD800 and cp <= 0xDBFF and s:sub(i, i + 1) == "\\u" then
          local lo = tonumber(s:sub(i + 2, i + 5), 16)
          if lo and lo >= 0xDC00 and lo <= 0xDFFF then
            cp = 0x10000 + (cp - 0xD800) * 0x400 + (lo - 0xDC00)
            i = i + 6
          end
        end
        if cp >= 0xD800 and cp <= 0xDFFF then cp = 0xFFFD end
        n = n + 1; out[n] = utf8_char(cp)
      else
        n = n + 1; out[n] = escapes[e] or e
        i = i + 2
      end
    end
  end
end

local function skip_nested(s, i)
  local depth, in_str = 0, false
  while i <= #s do
    local c = s:sub(i, i)
    if in_str then
      if c == "\\" then i = i + 1 elseif c == '"' then in_str = false end
    elseif c == '"' then in_str = true
    elseif c == "{" or c == "[" then depth = depth + 1
    elseif c == "}" or c == "]" then
      depth = depth - 1
      if depth == 0 then return i + 1 end
    end
    i = i + 1
  end
  return nil
end

-- Devuelve una tabla con los campos, o nil si la línea no es un objeto JSON válido.
-- Los objetos y listas anidados se guardan como texto JSON.
function M.decode(s)
  local i = s:find("%S")
  if not i or s:sub(i, i) ~= "{" then return nil end
  local obj = {}
  i = s:find("%S", i + 1)
  if i and s:sub(i, i) == "}" then return obj end
  while i do
    if s:sub(i, i) ~= '"' then return nil end
    local key
    key, i = read_string(s, i)
    if not key then return nil end
    i = s:find("%S", i)
    if not i or s:sub(i, i) ~= ":" then return nil end
    i = s:find("%S", i + 1)
    if not i then return nil end
    local c, value = s:sub(i, i), nil
    if c == '"' then
      value, i = read_string(s, i)
      if value == nil then return nil end
    elseif c == "{" or c == "[" then
      local j = skip_nested(s, i)
      if not j then return nil end
      value, i = s:sub(i, j - 1), j
    elseif s:sub(i, i + 3) == "true" then value, i = true, i + 4
    elseif s:sub(i, i + 4) == "false" then value, i = false, i + 5
    elseif s:sub(i, i + 3) == "null" then value, i = nil, i + 4
    else
      local num = s:match("^-?%d+%.?%d*[eE]?[-+]?%d*", i)
      if not num or num == "" or not tonumber(num) then return nil end
      value, i = tonumber(num), i + #num
    end
    obj[key] = value
    i = s:find("%S", i)
    if not i then return nil end
    local sep = s:sub(i, i)
    if sep == "}" then return obj end
    if sep ~= "," then return nil end
    i = s:find("%S", i + 1)
  end
  return nil
end

local function encode_string(v)
  return '"' .. tostring(v):gsub('[%c"\\]', function(c)
    if c == '"' then return '\\"' end
    if c == "\\" then return "\\\\" end
    return string.format("\\u%04x", c:byte())
  end) .. '"'
end

local function encode_value(v)
  local t = type(v)
  if t == "boolean" then return v and "true" or "false" end
  if t == "number" then
    if v ~= v or v == math.huge or v == -math.huge then return "0" end
    if v == math.floor(v) and math.abs(v) < 2 ^ 53 then return string.format("%d", v) end
    return (string.format("%.15g", v):gsub(",", "."))
  end
  if v == nil then return "null" end
  return encode_string(v)
end

-- ── lector ────────────────────────────────────────────────────────────────────────────────────────

local function file_size(path)
  local f = io.open(path, "rb")
  if not f then return 0 end
  local size = f:seek("end")
  f:close()
  return size or 0
end

-- effects_path: archivo que escribe el puente (--out). events_path: archivo de eventos (--events), opcional.
function M.new(effects_path, events_path, options)
  options = options or {}
  local self = setmetatable({}, M)
  self.effects_path = effects_path
  self.events_path = events_path
  self.offset = options.from_start and 0 or file_size(effects_path)
  self.pending = ""
  self.max_per_poll = options.max_per_poll or 50
  self.on_log = options.on_log -- función(texto) para errores; opcional
  return self
end

-- Devuelve una lista con los efectos nuevos (cada uno, una tabla: fx.action, fx.user, fx.value…).
-- Lee como mucho max_per_poll líneas por llamada; las demás salen en las siguientes.
function M:poll()
  local list = {}
  local size = file_size(self.effects_path)
  if size < self.offset then -- el archivo se vació o se recreó
    self.offset, self.pending = 0, ""
  end
  if size > self.offset then
    local f = io.open(self.effects_path, "rb")
    if f then
      f:seek("set", self.offset)
      local chunk = f:read("*a") or ""
      f:close()
      self.offset = self.offset + #chunk
      self.pending = self.pending .. chunk
    end
  end
  while #list < self.max_per_poll do
    local nl = self.pending:find("\n", 1, true)
    if not nl then break end -- línea a medias: se completa en la próxima lectura
    local line = self.pending:sub(1, nl - 1):gsub("\r$", "")
    self.pending = self.pending:sub(nl + 1)
    if line:find("%S") then
      local fx = M.decode(line)
      if fx then
        fx.raw = line
        list[#list + 1] = fx
      elseif self.on_log then
        self.on_log("[HiveShock] línea que no es JSON: " .. line)
      end
    end
  end
  return list
end

-- Escribe un evento para HiveShock (lo manda el puente). fields es opcional: { action = "spawn", pending = 3 }.
function M:send_event(name, fields)
  if not self.events_path then return false end
  local parts = { '"event":' .. encode_string(name) }
  for k, v in pairs(fields or {}) do
    parts[#parts + 1] = encode_string(k) .. ":" .. encode_value(v)
  end
  local f = io.open(self.events_path, "ab")
  if not f then return false end
  f:write("{" .. table.concat(parts, ",") .. "}\n")
  f:close()
  return true
end

return M
