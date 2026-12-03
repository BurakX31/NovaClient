package dev.nova.client;

import net.fabricmc.fabric.api.client.event.lifecycle.v1.ClientTickEvents;
import net.fabricmc.fabric.api.client.keybinding.v1.KeyBindingHelper;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElementRegistry;
import net.minecraft.client.option.KeyBinding;
import net.minecraft.client.util.InputUtil;
import net.minecraft.util.Identifier;
import org.lwjgl.glfw.GLFW;
import java.util.HashSet;
import java.util.Set;

public final class NovaClientHooks {
    private static KeyBinding clickGui;
    private static final Set<Integer> HELD_BINDS = new HashSet<>();
    private NovaClientHooks() {}

    public static void register() {
        clickGui = KeyBindingHelper.registerKeyBinding(new KeyBinding(
            "key.nova.clickgui", InputUtil.Type.KEYSYM, GLFW.GLFW_KEY_RIGHT_SHIFT, KeyBinding.Category.MISC));
        ClientTickEvents.END_CLIENT_TICK.register(client -> {
            while (clickGui.wasPressed()) client.setScreen(new NovaClickGui());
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
