// HiveShock SDK — receptor de efectos para ports y mods en C++17 (Windows, Linux, macOS).
// Un solo header, sin dependencias. En Windows enlaza ws2_32 (MSVC lo hace solo con el #pragma de abajo).
// Protocolo: https://github.com/Lexharden/HiveShock/blob/main/sdk/PROTOCOL.md
// Licencia: MIT. Cópialo en tu proyecto y cámbialo como quieras.
//
// Uso:
//   hiveshock::Listener hive;                    // puerto 43000, solo este equipo
//   if (!hive.start()) { /* puerto ocupado: ¿otro juego con HiveShock abierto? */ }
//
//   // Cada frame, en el hilo del juego, cuando el jugador pueda recibir efectos:
//   hiveshock::Effect fx;
//   while (hive.poll(fx)) {
//       if (fx.action() == "heal")        player_heal(fx.number("value", 16));
//       else if (fx.action() == "freeze") player_freeze(fx.number("duration", 5));
//       else hive.send_event("effect_rejected", {{"action", fx.action()}});
//       hud_toast(fx.user() + ": " + fx.action());
//   }
//
//   hive.send_event("player_death");             // al morir (no bloquea)
//   hive.stop();                                 // al cerrar el juego (también lo hace el destructor)
//
// ¿Ya usas nlohmann::json u otra librería? Usa fx.raw (la línea tal cual) y parsea con la tuya.

#pragma once

#include <atomic>
#include <chrono>
#include <clocale>
#include <condition_variable>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <deque>
#include <functional>
#include <map>
#include <mutex>
#include <string>
#include <thread>
#include <utility>
#include <vector>

#ifdef _WIN32
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <winsock2.h>
#include <ws2tcpip.h>
#ifdef _MSC_VER
#pragma comment(lib, "ws2_32.lib")
#endif
#else
#include <arpa/inet.h>
#include <netinet/in.h>
#include <sys/select.h>
#include <sys/socket.h>
#include <unistd.h>
#endif

namespace hiveshock {

constexpr int kDefaultGamePort = 43000;
constexpr int kDefaultEventPort = 43002;

// Un valor del mensaje: texto, número o booleano. Los objetos y listas anidados quedan como texto JSON.
struct Value {
    enum class Type { Null, String, Number, Bool, Raw } type = Type::Null;
    std::string text;   // String y Raw
    double number = 0;  // Number
    bool boolean = false;
};

// Un efecto recibido de HiveShock.
struct Effect {
    std::string raw;                      // la línea JSON tal cual llegó
    std::map<std::string, Value> fields;  // campos del mensaje

    // Qué hacer («heal», «spawn»…). Vacío si el mensaje no lo trae.
    std::string action() const { return string("action"); }
    // Nombre del espectador en UTF-8. Vacío en pruebas sin espectador.
    std::string user() const { return string("user"); }

    bool has(const std::string& key) const { return fields.count(key) != 0; }

    std::string string(const std::string& key, const std::string& fallback = "") const {
        auto it = fields.find(key);
        if (it == fields.end()) return fallback;
        switch (it->second.type) {
            case Value::Type::String:
            case Value::Type::Raw: return it->second.text;
            case Value::Type::Bool: return it->second.boolean ? "true" : "false";
            case Value::Type::Number: {
                char buf[64];
                std::snprintf(buf, sizeof buf, "%.15g", it->second.number);
                return buf;
            }
            default: return fallback;
        }
    }

    double number(const std::string& key, double fallback = 0) const {
        auto it = fields.find(key);
        if (it == fields.end()) return fallback;
        if (it->second.type == Value::Type::Number) return it->second.number;
        if (it->second.type == Value::Type::Bool) return it->second.boolean ? 1 : 0;
        return fallback;
    }

    bool boolean(const std::string& key, bool fallback = false) const {
        auto it = fields.find(key);
        if (it == fields.end()) return fallback;
        if (it->second.type == Value::Type::Bool) return it->second.boolean;
        if (it->second.type == Value::Type::Number) return it->second.number != 0;
        return fallback;
    }
};

namespace detail {

#ifdef _WIN32
using socket_t = SOCKET;
constexpr socket_t kInvalid = INVALID_SOCKET;
inline void close_socket(socket_t s) { closesocket(s); }
#else
using socket_t = int;
constexpr socket_t kInvalid = -1;
inline void close_socket(socket_t s) { ::close(s); }
#endif

inline void append_utf8(std::string& out, uint32_t cp) {
    if (cp < 0x80) {
        out += static_cast<char>(cp);
    } else if (cp < 0x800) {
        out += static_cast<char>(0xC0 | (cp >> 6));
        out += static_cast<char>(0x80 | (cp & 0x3F));
    } else if (cp < 0x10000) {
        out += static_cast<char>(0xE0 | (cp >> 12));
        out += static_cast<char>(0x80 | ((cp >> 6) & 0x3F));
        out += static_cast<char>(0x80 | (cp & 0x3F));
    } else {
        out += static_cast<char>(0xF0 | (cp >> 18));
        out += static_cast<char>(0x80 | ((cp >> 12) & 0x3F));
        out += static_cast<char>(0x80 | ((cp >> 6) & 0x3F));
        out += static_cast<char>(0x80 | (cp & 0x3F));
    }
}

// JSON mínimo: un objeto de un nivel, que es lo que manda HiveShock.
class Parser {
public:
    explicit Parser(const std::string& s) : s_(s) {}

    bool object(std::map<std::string, Value>& out) {
        ws();
        if (!eat('{')) return false;
        ws();
        if (eat('}')) return true;
        while (true) {
            ws();
            std::string key;
            if (!str(key)) return false;
            ws();
            if (!eat(':')) return false;
            ws();
            Value v;
            if (!value(v)) return false;
            out[key] = std::move(v);
            ws();
            if (eat(',')) continue;
            return eat('}');
        }
    }

private:
    const std::string& s_;
    size_t i_ = 0;

    bool eat(char c) {
        if (i_ < s_.size() && s_[i_] == c) { ++i_; return true; }
        return false;
    }
    void ws() { while (i_ < s_.size() && (s_[i_] == ' ' || s_[i_] == '\t' || s_[i_] == '\r' || s_[i_] == '\n')) ++i_; }
    bool lit(const char* word) {
        size_t n = std::char_traits<char>::length(word);
        if (s_.compare(i_, n, word) != 0) return false;
        i_ += n;
        return true;
    }

    bool hex4(uint32_t& out) {
        if (i_ + 4 > s_.size()) return false;
        out = 0;
        for (int k = 0; k < 4; ++k) {
            char c = s_[i_++];
            out <<= 4;
            if (c >= '0' && c <= '9') out |= static_cast<uint32_t>(c - '0');
            else if (c >= 'a' && c <= 'f') out |= static_cast<uint32_t>(c - 'a' + 10);
            else if (c >= 'A' && c <= 'F') out |= static_cast<uint32_t>(c - 'A' + 10);
            else return false;
        }
        return true;
    }

    bool str(std::string& out) {
        if (!eat('"')) return false;
        while (i_ < s_.size()) {
            char c = s_[i_++];
            if (c == '"') return true;
            if (c != '\\') { out += c; continue; }
            if (i_ >= s_.size()) return false;
            char e = s_[i_++];
            switch (e) {
                case 'n': out += '\n'; break;
                case 't': out += '\t'; break;
                case 'r': out += '\r'; break;
                case 'b': out += '\b'; break;
                case 'f': out += '\f'; break;
                case 'u': {
                    uint32_t cp;
                    if (!hex4(cp)) return false;
                    // Emoji y otros fuera del plano básico llegan como par sustituto: 🐝.
                    if (cp >= 0xD800 && cp <= 0xDBFF && s_.compare(i_, 2, "\\u") == 0) {
                        size_t back = i_;
                        i_ += 2;
                        uint32_t lo;
                        if (hex4(lo) && lo >= 0xDC00 && lo <= 0xDFFF) cp = 0x10000 + ((cp - 0xD800) << 10) + (lo - 0xDC00);
                        else i_ = back;
                    }
                    if (cp >= 0xD800 && cp <= 0xDFFF) cp = 0xFFFD;  // sustituto suelto
                    append_utf8(out, cp);
                    break;
                }
                default: out += e; break;  // \" \\ \/
            }
        }
        return false;
    }

    bool nested(std::string& out) {
        size_t start = i_;
        int depth = 0;
        bool in_str = false;
        for (; i_ < s_.size(); ++i_) {
            char c = s_[i_];
            if (in_str) {
                if (c == '\\') ++i_;
                else if (c == '"') in_str = false;
                continue;
            }
            if (c == '"') in_str = true;
            else if (c == '{' || c == '[') ++depth;
            else if ((c == '}' || c == ']') && --depth == 0) {
                ++i_;
                out = s_.substr(start, i_ - start);
                return true;
            }
        }
        return false;
    }

    bool value(Value& v) {
        if (i_ >= s_.size()) return false;
        char c = s_[i_];
        if (c == '"') { v.type = Value::Type::String; return str(v.text); }
        if (c == '{' || c == '[') { v.type = Value::Type::Raw; return nested(v.text); }
        if (lit("true")) { v.type = Value::Type::Bool; v.boolean = true; return true; }
        if (lit("false")) { v.type = Value::Type::Bool; v.boolean = false; return true; }
        if (lit("null")) { v.type = Value::Type::Null; return true; }
        size_t start = i_;
        while (i_ < s_.size() && std::string("+-0123456789.eE").find(s_[i_]) != std::string::npos) ++i_;
        if (i_ == start) return false;
        // strtod depende del locale (coma decimal en es-ES): parseamos con '.' a mano si hace falta.
        std::string num = s_.substr(start, i_ - start);
        char* end = nullptr;
        v.number = std::strtod(num.c_str(), &end);
        if (end != num.c_str() + num.size()) {
            auto dot = num.find('.');
            if (dot != std::string::npos) {
                const char* point = std::localeconv() ? std::localeconv()->decimal_point : ".";
                num.replace(dot, 1, point);
                v.number = std::strtod(num.c_str(), nullptr);
            }
        }
        v.type = Value::Type::Number;
        return true;
    }
};

inline void write_json_string(std::string& out, const std::string& s) {
    out += '"';
    for (unsigned char c : s) {
        if (c == '"' || c == '\\') { out += '\\'; out += static_cast<char>(c); }
        else if (c < 0x20) {
            char buf[8];
            std::snprintf(buf, sizeof buf, "\\u%04x", c);
            out += buf;
        } else out += static_cast<char>(c);
    }
    out += '"';
}

}  // namespace detail

// Un campo de un evento: texto, número o booleano.
struct EventField {
    std::string key;
    std::string json;  // ya codificado
    EventField(std::string k, const std::string& v) : key(std::move(k)) { detail::write_json_string(json, v); }
    EventField(std::string k, const char* v) : EventField(std::move(k), std::string(v ? v : "")) {}
    EventField(std::string k, bool v) : key(std::move(k)), json(v ? "true" : "false") {}
    EventField(std::string k, int v) : key(std::move(k)), json(std::to_string(v)) {}
    EventField(std::string k, long long v) : key(std::move(k)), json(std::to_string(v)) {}
    EventField(std::string k, double v) : key(std::move(k)) {
        char buf[64];
        std::snprintf(buf, sizeof buf, "%.15g", v);
        json = buf;
        for (auto& ch : json) if (ch == ',') ch = '.';  // locale con coma decimal
    }
};

// Escucha los efectos de HiveShock en un hilo propio y los deja en una cola para el hilo del juego.
// También manda eventos a HiveShock sin bloquear nunca al juego.
class Listener {
public:
    // port: gamePort del perfil. allow_lan: aceptar efectos de otros equipos (déjalo en false salvo que el jugador
    // lo active). event_port: eventPort del perfil.
    explicit Listener(int port = kDefaultGamePort, bool allow_lan = false, int event_port = kDefaultEventPort)
        : port_(port), allow_lan_(allow_lan), event_port_(event_port) {}

    ~Listener() { stop(); }
    Listener(const Listener&) = delete;
    Listener& operator=(const Listener&) = delete;

    // Mensajes de diagnóstico. Se llama desde hilos de fondo: que sea rápido y seguro entre hilos.
    std::function<void(const std::string&)> on_log;

    // Máximo de efectos esperando; lo que llegue después se descarta.
    size_t max_pending = 1000;

    // Un evento que no se pudo entregar en este tiempo (HiveShock cerrado) se descarta.
    std::chrono::seconds event_max_age{15};

    // Abre el puerto. Devuelve false si no se pudo (puerto ocupado).
    bool start() {
        if (running_) return true;
#ifdef _WIN32
        WSADATA wsa;
        if (WSAStartup(MAKEWORD(2, 2), &wsa) != 0) return false;
        wsa_started_ = true;
#endif
        listen_ = ::socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);
        if (listen_ == detail::kInvalid) return fail_start("no se pudo crear el socket");
#ifndef _WIN32
        int yes = 1;
        setsockopt(listen_, SOL_SOCKET, SO_REUSEADDR, reinterpret_cast<const char*>(&yes), sizeof yes);
#endif
        sockaddr_in addr{};
        addr.sin_family = AF_INET;
        addr.sin_port = htons(static_cast<uint16_t>(port_));
        addr.sin_addr.s_addr = htonl(allow_lan_ ? INADDR_ANY : INADDR_LOOPBACK);
        if (::bind(listen_, reinterpret_cast<sockaddr*>(&addr), sizeof addr) != 0 || ::listen(listen_, 16) != 0) {
            return fail_start("el puerto " + std::to_string(port_) + " está ocupado");
        }
        running_ = true;
        accept_thread_ = std::thread([this] { accept_loop(); });
        event_thread_ = std::thread([this] { event_loop(); });
        log(std::string("Escuchando efectos en ") + (allow_lan_ ? "0.0.0.0:" : "127.0.0.1:") + std::to_string(port_));
        return true;
    }

    void stop() {
        if (!running_.exchange(false)) return;
        events_cv_.notify_all();
        if (accept_thread_.joinable()) accept_thread_.join();
        if (event_thread_.joinable()) event_thread_.join();
        if (listen_ != detail::kInvalid) detail::close_socket(listen_);
        listen_ = detail::kInvalid;
#ifdef _WIN32
        if (wsa_started_) WSACleanup();
        wsa_started_ = false;
#endif
    }

    bool running() const { return running_; }

    // Saca el siguiente efecto. Llámalo desde el hilo del juego.
    bool poll(Effect& out) {
        std::lock_guard<std::mutex> lock(effects_mutex_);
        if (effects_.empty()) return false;
        out = std::move(effects_.front());
        effects_.pop_front();
        return true;
    }

    // Mira el siguiente efecto sin sacarlo (p. ej. para esperar a que haya sitio para un enemigo).
    bool peek(Effect& out) const {
        std::lock_guard<std::mutex> lock(effects_mutex_);
        if (effects_.empty()) return false;
        out = effects_.front();
        return true;
    }

    size_t pending() const {
        std::lock_guard<std::mutex> lock(effects_mutex_);
        return effects_.size();
    }

    // Vacía la cola (acción «clear_queue»). Devuelve cuántos había.
    size_t clear() {
        std::lock_guard<std::mutex> lock(effects_mutex_);
        size_t n = effects_.size();
        effects_.clear();
        return n;
    }

    // Manda un evento a HiveShock. No bloquea: si HiveShock no está abierto, se descarta al rato.
    //   hive.send_event("player_death");
    //   hive.send_event("spawn_queue", {{"pending", 2}, {"active", 5}, {"load", 9}, {"max", 14}});
    void send_event(const std::string& name, std::initializer_list<EventField> fields = {}) {
        std::string line = "{\"event\":";
        detail::write_json_string(line, name);
        for (const auto& f : fields) {
            line += ',';
            detail::write_json_string(line, f.key);
            line += ':';
            line += f.json;
        }
        line += "}\n";
        {
            std::lock_guard<std::mutex> lock(events_mutex_);
            if (events_.size() >= 256) events_.pop_front();
            events_.emplace_back(std::chrono::steady_clock::now(), std::move(line));
        }
        events_cv_.notify_one();
    }

private:
    int port_;
    bool allow_lan_;
    int event_port_;
    std::atomic<bool> running_{false};
    detail::socket_t listen_ = detail::kInvalid;
#ifdef _WIN32
    bool wsa_started_ = false;
#endif
    std::thread accept_thread_;
    std::thread event_thread_;
    mutable std::mutex effects_mutex_;
    std::deque<Effect> effects_;
    std::mutex events_mutex_;
    std::condition_variable events_cv_;
    std::deque<std::pair<std::chrono::steady_clock::time_point, std::string>> events_;

    bool fail_start(const std::string& why) {
        log("No se pudo abrir: " + why);
        if (listen_ != detail::kInvalid) detail::close_socket(listen_);
        listen_ = detail::kInvalid;
#ifdef _WIN32
        if (wsa_started_) WSACleanup();
        wsa_started_ = false;
#endif
        return false;
    }

    void log(const std::string& msg) {
        if (on_log) on_log("[HiveShock] " + msg);
    }

    // Espera a que el socket tenga datos o conexiones, hasta ms milisegundos.
    static bool readable(detail::socket_t s, int ms) {
        fd_set set;
        FD_ZERO(&set);
        FD_SET(s, &set);
        timeval tv{ms / 1000, (ms % 1000) * 1000};
        return ::select(static_cast<int>(s + 1), &set, nullptr, nullptr, &tv) > 0;
    }

    void accept_loop() {
        while (running_) {
            if (!readable(listen_, 200)) continue;  // despierta a menudo para poder parar
            detail::socket_t client = ::accept(listen_, nullptr, nullptr);
            if (client == detail::kInvalid) continue;
            // HiveShock manda los efectos de uno en uno: atender cada conexión aquí mismo basta.
            std::string data;
            char buf[4096];
            auto deadline = std::chrono::steady_clock::now() + std::chrono::seconds(2);
            while (running_ && data.size() < 64 * 1024 && std::chrono::steady_clock::now() < deadline) {
                if (!readable(client, 100)) continue;
                auto n = ::recv(client, buf, sizeof buf, 0);
                if (n <= 0) break;
                data.append(buf, static_cast<size_t>(n));
                if (data.find('\n') != std::string::npos) break;
            }
            detail::close_socket(client);
            handle(data);
        }
    }

    void handle(const std::string& data) {
        size_t start = 0;
        while (start < data.size()) {
            size_t end = data.find('\n', start);
            if (end == std::string::npos) end = data.size();
            std::string line = data.substr(start, end - start);
            start = end + 1;
            while (!line.empty() && (line.back() == '\r' || line.back() == ' ')) line.pop_back();
            if (line.empty()) continue;

            Effect fx;
            fx.raw = line;
            if (!detail::Parser(fx.raw).object(fx.fields)) {
                log("Mensaje que no es JSON: " + line);
                continue;
            }
            std::lock_guard<std::mutex> lock(effects_mutex_);
            if (effects_.size() >= max_pending) {
                log("Cola llena: efecto descartado: " + line);
                continue;
            }
            effects_.push_back(std::move(fx));
        }
    }

    void event_loop() {
        detail::socket_t conn = detail::kInvalid;
        while (running_) {
            std::pair<std::chrono::steady_clock::time_point, std::string> item;
            {
                std::unique_lock<std::mutex> lock(events_mutex_);
                events_cv_.wait_for(lock, std::chrono::milliseconds(500), [this] { return !events_.empty() || !running_; });
                if (events_.empty()) continue;
                item = std::move(events_.front());
                events_.pop_front();
            }
            while (running_ && std::chrono::steady_clock::now() - item.first < event_max_age) {
                if (conn == detail::kInvalid) conn = connect_events();
                if (conn != detail::kInvalid &&
                    send_all(conn, item.second)) {
                    break;
                }
                if (conn != detail::kInvalid) detail::close_socket(conn);
                conn = detail::kInvalid;
                std::this_thread::sleep_for(std::chrono::seconds(1));  // HiveShock cerrado: reintenta sin prisa
            }
        }
        if (conn != detail::kInvalid) detail::close_socket(conn);
    }

    detail::socket_t connect_events() {
        detail::socket_t s = ::socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);
        if (s == detail::kInvalid) return s;
#ifdef SO_NOSIGPIPE
        int one = 1;  // macOS: que HiveShock cerrado no mate al juego con SIGPIPE
        setsockopt(s, SOL_SOCKET, SO_NOSIGPIPE, &one, sizeof one);
#endif
        sockaddr_in addr{};
        addr.sin_family = AF_INET;
        addr.sin_port = htons(static_cast<uint16_t>(event_port_));
        addr.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
        if (::connect(s, reinterpret_cast<sockaddr*>(&addr), sizeof addr) != 0) {
            detail::close_socket(s);
            return detail::kInvalid;
        }
        return s;
    }

    static bool send_all(detail::socket_t s, const std::string& data) {
#if defined(MSG_NOSIGNAL)
        const int flags = MSG_NOSIGNAL;  // que HiveShock cerrado no mate al juego con SIGPIPE
#else
        const int flags = 0;
#endif
        size_t sent = 0;
        while (sent < data.size()) {
            auto n = ::send(s, data.data() + sent, static_cast<int>(data.size() - sent), flags);
            if (n <= 0) return false;
            sent += static_cast<size_t>(n);
        }
        return true;
    }
};

}  // namespace hiveshock
