// Ejemplo mínimo: un «juego» de consola que aplica los efectos de HiveShock.
//   g++ -std=c++17 -pthread example.cpp -o example        (Linux/macOS)
//   cl /std:c++17 /EHsc example.cpp                         (Windows)
#include "hiveshock.hpp"

#include <cstdio>

int main() {
    hiveshock::Listener hive;
    hive.on_log = [](const std::string& msg) { std::printf("%s\n", msg.c_str()); };
    if (!hive.start()) return 1;

    int hearts = 3;
    for (int frame = 0; frame < 60 * 60; ++frame) {  // un minuto a 60 fps
        hiveshock::Effect fx;
        while (hive.poll(fx)) {
            const std::string who = fx.user().empty() ? "Alguien" : fx.user();
            if (fx.action() == "heal") {
                hearts += static_cast<int>(fx.number("value", 1));
                std::printf("%s te cura: %d corazones\n", who.c_str(), hearts);
            } else if (fx.action() == "damage") {
                hearts -= static_cast<int>(fx.number("value", 1));
                std::printf("%s te hace daño: %d corazones\n", who.c_str(), hearts);
                if (hearts <= 0) {
                    hive.send_event("player_death");
                    hearts = 3;
                }
            } else if (fx.action() == "clear_queue") {
                hive.clear();
            } else {
                std::printf("Efecto desconocido: %s\n", fx.raw.c_str());
                hive.send_event("effect_rejected", {{"action", fx.action()}, {"user", fx.user()}});
            }
        }
        std::this_thread::sleep_for(std::chrono::milliseconds(16));
    }
    return 0;
}
