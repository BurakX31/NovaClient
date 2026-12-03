package dev.nova.client;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.entity.EquipmentSlot;
import net.minecraft.entity.effect.StatusEffectInstance;
import net.minecraft.item.ItemStack;
import net.minecraft.util.math.Direction;
import org.lwjgl.glfw.GLFW;

import java.time.LocalTime;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.Locale;
import java.util.Optional;

public final class NovaHud {
    private static final int MINT = 0xffa9f0c9;
    private static final int WHITE = 0xfff3f7f5;
    private static final int MUTED = 0xff9aa8a3;
    private static final int PANEL = 0xd90b1116;
    private static final int EDGE = 0xff304139;
    private NovaHud() {}

    public static void render(DrawContext draw) {
        MinecraftClient mc = MinecraftClient.getInstance();
        if (mc.player == null || mc.options.hudHidden) return;
        int left = 12, y = 12;
        if (on("Nova Branding")) {
            panel(draw, left, y, 174, 38);
            draw.fill(left, y + 5, left + 2, y + 33, MINT);
            text(draw, "NOVA CLIENT", left + 11, y + 8, WHITE);
            text(draw, mc.getCurrentServerEntry() == null ? "WORLD / SINGLEPLAYER" : "JAVA  /  FABRIC", left + 11, y + 22, MUTED);
            y += 44;
        }
        if (on("FPS")) { stat(draw, "FPS", Integer.toString(mc.getCurrentFps()), left, y, 148); y += 22; }
        if (on("Ping")) {
            int ping = mc.getNetworkHandler() == null ? -1 : Optional.ofNullable(mc.getNetworkHandler().getPlayerListEntry(mc.player.getUuid())).map(entry -> entry.getLatency()).orElse(-1);
            stat(draw, "PING", ping < 0 ? "--" : ping + " ms", left, y, 148); y += 22;
        }
        if (on("Coordinates")) {
            String xyz = String.format(Locale.ROOT, "%.1f  %.1f  %.1f", mc.player.getX(), mc.player.getY(), mc.player.getZ());
            stat(draw, "XYZ", xyz, left, y, 188); y += 22;
        }
        if (on("Direction")) {
            Direction direction = mc.player.getHorizontalFacing();
            stat(draw, "YÖN", direction.asString().toUpperCase(Locale.ROOT), left, y, 148); y += 22;
        }
        if (on("Server Address")) {
            var server = mc.getCurrentServerEntry();
            String address = server == null ? "Tek oyunculu dünya" : server.address;
            stat(draw, "SUNUCU", trim(address, 28), left, y, 230); y += 22;
        }
        if (on("Biome")) {
            String biome = mc.world.getBiome(mc.player.getBlockPos()).getKey()
                    .map(key -> key.getValue().getPath()).orElse("unknown").replace('_', ' ');
            stat(draw, "BİYOM", biome, left, y, 188); y += 22;
        }
        if (on("CPS")) {
            stat(draw, "CPS  L / R", NovaClicks.leftCps() + "  /  " + NovaClicks.rightCps(), left, y, 148);
            y += 22;
        }
        if (on("Clock")) stat(draw, "SAAT", LocalTime.now().format(DateTimeFormatter.ofPattern("HH:mm")), left, y, 148);

        if (on("Potion Effects")) renderEffects(draw, mc);
        if (on("Armor HUD")) renderArmor(draw, mc);
        if (on("Keystrokes")) renderKeystrokes(draw, mc);
        if (on("Module List")) renderModuleList(draw, mc);
    }

    private static void renderEffects(DrawContext draw, MinecraftClient mc) {
        int x = 12, y = draw.getScaledWindowHeight() - 18;
        for (StatusEffectInstance effect : mc.player.getStatusEffects()) {
            String name = effect.getEffectType().value().getName().getString();
            String duration = String.format(Locale.ROOT, "%d:%02d", effect.getDuration() / 1200, (effect.getDuration() / 20) % 60);
            String label = name + " " + (effect.getAmplifier() + 1) + "  " + duration;
            y -= 22;
            panel(draw, x, y, Math.min(220, mc.textRenderer.getWidth(label) + 20), 19);
            text(draw, label, x + 9, y + 6, WHITE);
        }
    }

    private static void renderArmor(DrawContext draw, MinecraftClient mc) {
        int x = draw.getScaledWindowWidth() - 12, y = draw.getScaledWindowHeight() - 30;
        for (EquipmentSlot slot : new EquipmentSlot[]{EquipmentSlot.FEET, EquipmentSlot.LEGS, EquipmentSlot.CHEST, EquipmentSlot.HEAD}) {
            ItemStack stack = mc.player.getEquippedStack(slot);
            if (stack.isEmpty()) continue;
            x -= 78;
            panel(draw, x, y, 74, 24);
            draw.drawItem(stack, x + 4, y + 3);
            String durability = stack.isDamageable() ? (100 - stack.getDamage() * 100 / stack.getMaxDamage()) + "%" : "∞";
            text(draw, durability, x + 29, y + 9, WHITE);
            x -= 5;
        }
    }

    private static void renderModuleList(DrawContext draw, MinecraftClient mc) {
        List<ClientModule> active = new ArrayList<>(NovaModules.all().stream()
                .filter(module -> module.enabled() && !module.name().equals("Module List"))
                .sorted(Comparator.comparingInt((ClientModule module) -> mc.textRenderer.getWidth(module.name())).reversed())
                .toList());
        int x = draw.getScaledWindowWidth() - 12, y = 12;
        for (ClientModule module : active) {
            int width = mc.textRenderer.getWidth(module.name()) + 22;
            panel(draw, x - width, y, width, 19);
            draw.fill(x - 2, y, x, y + 19, MINT);
            text(draw, module.name(), x - width + 9, y + 6, WHITE);
            y += 21;
        }
    }

    private static void renderKeystrokes(DrawContext draw, MinecraftClient mc) {
        int x = draw.getScaledWindowWidth() / 2 - 67, y = draw.getScaledWindowHeight() - 112;
        panel(draw, x, y, 134, 94);
        key(draw, "W", x + 43, y + 7, mc.options.forwardKey.isPressed(), 24);
        key(draw, "A", x + 16, y + 34, mc.options.leftKey.isPressed(), 24);
        key(draw, "S", x + 43, y + 34, mc.options.backKey.isPressed(), 24);
        key(draw, "D", x + 70, y + 34, mc.options.rightKey.isPressed(), 24);
        key(draw, "JUMP", x + 16, y + 61, mc.options.jumpKey.isPressed(), 48);
        long handle = mc.getWindow().getHandle();
        key(draw, "LMB", x + 69, y + 61, GLFW.glfwGetMouseButton(handle, GLFW.GLFW_MOUSE_BUTTON_1) == GLFW.GLFW_PRESS, 22);
        key(draw, "RMB", x + 94, y + 61, GLFW.glfwGetMouseButton(handle, GLFW.GLFW_MOUSE_BUTTON_2) == GLFW.GLFW_PRESS, 22);
    }

    private static void key(DrawContext draw, String label, int x, int y, boolean pressed, int width) {
        round(draw, x, y, width, 22, 4, pressed ? MINT : 0xff202a2e);
        int color = pressed ? 0xff0b1510 : WHITE;
        draw.drawCenteredTextWithShadow(MinecraftClient.getInstance().textRenderer, label, x + width / 2, y + 7, color);
    }

    private static boolean on(String name) { return NovaModules.find(name).map(ClientModule::enabled).orElse(false); }
    private static void stat(DrawContext draw, String name, String value, int x, int y, int width) {
        panel(draw, x, y, width, 19);
        text(draw, name, x + 8, y + 6, MINT);
        int textWidth = MinecraftClient.getInstance().textRenderer.getWidth(value);
        text(draw, value, x + width - textWidth - 8, y + 6, WHITE);
    }
    private static String trim(String value, int max) { return value.length() <= max ? value : value.substring(0, max - 1) + "…"; }
    private static void text(DrawContext draw, String value, int x, int y, int color) { draw.drawTextWithShadow(MinecraftClient.getInstance().textRenderer, value, x, y, color); }
    private static void panel(DrawContext draw, int x, int y, int width, int height) {
        round(draw, x, y, width, height, 5, PANEL);
        draw.fill(x + 5, y, x + width - 5, y + 1, EDGE);
    }
    private static void round(DrawContext draw, int x, int y, int width, int height, int radius, int color) {
        if (radius <= 0) { draw.fill(x, y, x + width, y + height, color); return; }
        draw.fill(x + radius, y, x + width - radius, y + height, color);
        for (int i = 0; i < radius; i++) {
            int inset = radius - (int)Math.sqrt(radius * radius - (radius - i) * (radius - i));
            draw.fill(x + inset, y + i, x + width - inset, y + i + 1, color);
            draw.fill(x + inset, y + height - i - 1, x + width - inset, y + height - i, color);
        }
    }
}
