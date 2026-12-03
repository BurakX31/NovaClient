package dev.nova.client;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Optional;

public final class NovaModules {
    private static final List<ClientModule> MODULES = new ArrayList<>();
    private NovaModules() {}

    public static void registerDefaults() {
        if (!MODULES.isEmpty()) return;
        add("Keystrokes", "Live WASD, jump and mouse buttons.", ModuleCategory.HUD, true);
        add("CPS", "Live left and right clicks per second.", ModuleCategory.HUD, true);
        add("FPS", "Current frame rate.", ModuleCategory.HUD, true);
        add("Ping", "Latency to the current server.", ModuleCategory.HUD, true);
        add("Coordinates", "Your current XYZ position.", ModuleCategory.HUD, true);
        add("Armor HUD", "Equipped armor and durability.", ModuleCategory.HUD, true);
        add("Potion Effects", "Active effects and remaining time.", ModuleCategory.HUD, true);
        add("Module List", "A live list of enabled Nova features.", ModuleCategory.HUD, true);
        add("Nova Branding", "A small Nova Client identity panel.", ModuleCategory.HUD, true);
        add("Clock", "Local time.", ModuleCategory.HUD, false);

        add("Server Address", "Shows the current server address.", ModuleCategory.INFO, true);
        add("Direction", "Shows your compass direction.", ModuleCategory.INFO, true);
        add("Biome", "Shows the biome you are standing in.", ModuleCategory.INFO, false);

        add("Chat Heads", "Shows player faces beside chat messages.", ModuleCategory.CHAT, true);
    }

    private static void add(String name, String description, ModuleCategory category, boolean enabled) {
        MODULES.add(new ClientModule(name, description, category, enabled));
    }

    public static List<ClientModule> all() { return Collections.unmodifiableList(MODULES); }
    public static Optional<ClientModule> find(String name) { return MODULES.stream().filter(m -> m.name().equals(name)).findFirst(); }
}
