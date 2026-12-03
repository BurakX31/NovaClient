package dev.nova.client;

import net.fabricmc.fabric.api.client.event.lifecycle.v1.ClientTickEvents;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElementRegistry;
import net.minecraft.client.util.InputUtil;
import net.minecraft.util.Identifier;
import org.lwjgl.glfw.GLFW;
import java.util.HashSet;
import java.util.Set;

public final class NovaClientHooks {
    private static boolean rightShiftDown;
    private static final Set<Integer> HELD_BINDS = new HashSet<>();
    private NovaClientHooks() {}

    public static void register() {
        ClientTickEvents.END_CLIENT_TICK.register(client -> {
            boolean shiftPressed = GLFW.glfwGetKey(client.getWindow().getHandle(), GLFW.GLFW_KEY_RIGHT_SHIFT) == GLFW.GLFW_PRESS;
            if (shiftPressed && !rightShiftDown && client.player != null) {
                if (client.currentScreen instanceof NovaClickGui) client.setScreen(null);
                else if (client.currentScreen == null) client.setScreen(new NovaClickGui());
            }
            rightShiftDown = shiftPressed;
            NovaClicks.tick(client);
            if (client.player == null) { HELD_BINDS.clear(); return; }
            for (ClientModule module : NovaModules.all()) {
                int code = module.keyCode();
                if (code == 0) continue;
                boolean down = InputUtil.isKeyPressed(client.getWindow(), code);
                if (down && HELD_BINDS.add(code)) {
                    module.setEnabled(!module.enabled());
                    NovaConfig.save();
                } else if (!down) HELD_BINDS.remove(code);
            }
        });
        HudElementRegistry.addLast(Identifier.of("nova", "hud"), (draw, delta) -> NovaHud.render(draw));
    }
}

