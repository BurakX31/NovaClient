package dev.nova.client;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.gui.Click;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.gui.screen.Screen;
import net.minecraft.client.input.CharInput;
import net.minecraft.client.input.KeyInput;
import net.minecraft.text.Text;
import org.lwjgl.glfw.GLFW;
import java.util.*;
import java.util.stream.Collectors;

public final class NovaClickGui extends Screen {
    private static final int BG = 0xff0b0d12, PANEL = 0xff11141b, SURFACE = 0xff171b24;
    private static final int SURFACE_HOVER = 0xff202a31, ACCENT = 0xffa9f0c9, ACCENT_SOFT = 0xff203b32;
    private static final int WHITE = 0xfff4f7f5, MUTED = 0xff929e9a, GREEN = 0xff83d6b1;
    private ModuleCategory selected = ModuleCategory.HUD;
    private ClientModule detailsModule;
    private ClientModule binding;
    private String search = "";
    private boolean searchFocused;
    private int scroll;

    public NovaClickGui() { super(Text.literal("Nova Client")); }

    @Override public void render(DrawContext d, int mouseX, int mouseY, float delta) {
        int w = Math.min(1040, width - 36), h = Math.min(640, height - 36);
        int x = (width - w) / 2, y = (height - h) / 2;
        round(d, 0, 0, width, height, 0, 0xd9000000);
        round(d, x, y, w, h, 14, BG);
        d.fill(x, y + 10, x + 1, y + h - 10, 0xff232632);
        d.fill(x + 1, y, x + w - 1, y + 1, 0xff232632);
        int navW = 176;
        d.fill(x + navW, y + 1, x + navW + 1, y + h - 1, 0xff222630);
        draw(d, "NOVA", x + 22, y + 21, 0xffe9e5fa, 13);
        draw(d, "NOVA HUD  /  FABRIC", x + 22, y + 41, MUTED, 8);
        draw(d, "X", x + w - 30, y + 23, MUTED, 10);
        draw(d, "NAVIGATION", x + 20, y + 83, 0xff656a7b, 7);

        int ny = y + 101;
        for (ModuleCategory category : ModuleCategory.values()) {
            boolean active = category == selected;
            String label = categoryLabel(category);
            if (active) round(d, x + 12, ny - 5, navW - 24, 31, 7, ACCENT_SOFT);
            draw(d, categoryGlyph(category), x + 25, ny + 3, active ? ACCENT : MUTED, 9);
            draw(d, label, x + 48, ny + 3, active ? WHITE : 0xffb1b4c2, 9);
            int count = count(category);
            drawRight(d, String.valueOf(count), x + navW - 24, ny + 4, active ? ACCENT : 0xff696d7b, 7);
            ny += 39;
        }
        round(d, x + 14, y + h - 59, navW - 28, 42, 7, 0xff151923);
        draw(d, "NOVA  •  FABRIC", x + 25, y + h - 48, 0xffc8c2da, 7);
        draw(d, "Right Shift opens menu", x + 25, y + h - 33, MUTED, 7);

        int cx = x + navW + 22;
        int contentW = w - navW - 44;
        draw(d, selected == ModuleCategory.HUD ? "HUD & OVERLAYS" : categoryLabel(selected).toUpperCase(Locale.ROOT), cx, y + 78, WHITE, 12);
        draw(d, "Nova özelliklerini seç; ayarların otomatik kaydedilir.", cx, y + 98, MUTED, 8);
        int activeCount = (int) NovaModules.all().stream().filter(ClientModule::enabled).count();
        drawRight(d, activeCount + " ACTIVE", x + w - 24, y + 80, GREEN, 8);

        int searchW = 220, searchX = x + w - searchW - 23, searchY = y + 20;
        round(d, searchX, searchY, searchW, 32, 7, searchFocused ? 0xff222636 : SURFACE);
        draw(d, "/", searchX + 11, searchY + 9, ACCENT, 11);
        draw(d, search.isEmpty() ? "Search modules" : search, searchX + 31, searchY + 10, search.isEmpty() ? MUTED : WHITE, 8);

        List<ClientModule> modules = NovaModules.all().stream()
            .filter(m -> m.category() == selected)
            .filter(m -> search.isBlank() || m.name().toLowerCase(Locale.ROOT).contains(search.toLowerCase(Locale.ROOT)))
            .collect(Collectors.toList());
        int drawerW = detailsModule == null ? 0 : 254;
        int gap = detailsModule == null ? 0 : 14;
        int gridW = contentW - drawerW - gap;
        int columns = detailsModule == null ? 2 : 1;
        int cardW = Math.max(160, (gridW - (columns - 1) * 12) / columns);
        int cardH = 72, rowGap = 10, cardY = y + 130;
        int rowsVisible = Math.max(1, (h - 168) / (cardH + rowGap));
        int maxScroll = Math.max(0, modules.size() - rowsVisible * columns);
        scroll = Math.min(scroll, maxScroll);
        for (int i = scroll; i < Math.min(modules.size(), scroll + rowsVisible * columns); i++) {
            ClientModule module = modules.get(i);
            int item = i - scroll, col = item % columns, row = item / columns;
            int bx = cx + col * (cardW + 12), by = cardY + row * (cardH + rowGap);
            boolean hover = mouseX >= bx && mouseX <= bx + cardW && mouseY >= by && mouseY <= by + cardH;
            round(d, bx, by, cardW, cardH, 8, hover ? SURFACE_HOVER : SURFACE);
            d.fill(bx + 1, by + 10, bx + 2, by + cardH - 10, module.enabled() ? ACCENT : 0xff313642);
            draw(d, module.name(), bx + 13, by + 13, WHITE, 9);
            String description = module.description();
            if (description.length() > 38) description = description.substring(0, 36) + "…";
            draw(d, description, bx + 13, by + 32, MUTED, 7);
            String bindLabel = module.keyCode() == 0 ? "SET KEY" : keyName(module.keyCode());
            round(d, bx + cardW - 131, by + 24, 51, 23, 6, SURFACE_HOVER);
            drawCentered(d, binding == module ? "PRESS KEY" : bindLabel, bx + cardW - 131, by + 31, 51, binding == module ? ACCENT : 0xffc1c3ce, 6);
            round(d, bx + cardW - 69, by + 25, 19, 19, 6, detailsModule == module ? ACCENT_SOFT : SURFACE_HOVER);
            drawCentered(d, "···", bx + cardW - 69, by + 29, 19, detailsModule == module ? ACCENT : MUTED, 8);
            toggle(d, bx + cardW - 42, by + 25, module.enabled());
        }
        if (modules.isEmpty()) {
            draw(d, search.isBlank() ? "Nothing in this category yet" : "No modules match your search", cx + 18, cardY + 18, MUTED, 9);
        }
        if (detailsModule != null) renderDetails(d, cx + gridW + gap, cardY, drawerW, h - 168, detailsModule);
        draw(d, "NOVA CLIENT  /  OYUN İÇİ ÖZELLİKLER", x + 20, y + h - 25, 0xff7c9188, 7);
        drawRight(d, "ESC  KAPAT   ·   SCROLL  GEZ", x + w - 22, y + h - 25, 0xff929e9a, 7);
        if (binding != null) {
            round(d, x + w / 2 - 150, y + h - 64, 300, 34, 8, 0xff29233e);
            drawCentered(d, "PRESS A KEY TO BIND  ·  ESC TO CANCEL", x + w / 2 - 140, y + h - 53, 280, WHITE, 7);
        }
    }

    private void renderDetails(DrawContext d, int x, int y, int w, int h, ClientModule module) {
        round(d, x, y, w, h, 9, 0xff151923);
        draw(d, "MODULE SETTINGS", x + 14, y + 15, MUTED, 7);
        draw(d, module.name(), x + 14, y + 36, WHITE, 11);
        int cy = y + 59;
        String description = module.description();
        for (String line : wrap(description, w - 28, 8)) { draw(d, line, x + 14, cy, MUTED, 7); cy += 12; }
        cy += 12;
        d.fill(x + 14, cy, x + w - 14, cy + 1, 0xff2a2e39);
        cy += 16;
        draw(d, "ENABLED", x + 14, cy, WHITE, 8);
        toggle(d, x + w - 51, cy - 4, module.enabled());
        cy += 35;
        draw(d, "KEYBIND", x + 14, cy, WHITE, 8);
        round(d, x + 14, cy + 15, w - 28, 31, 7, SURFACE_HOVER);
        drawCentered(d, binding == module ? "PRESS A KEY…" : (module.keyCode() == 0 ? "Click to assign" : keyName(module.keyCode())), x + 14, cy + 25, w - 28, binding == module ? ACCENT : WHITE, 8);
        cy += 65;
        draw(d, "ADDITIONAL OPTIONS", x + 14, cy, MUTED, 7);
        draw(d, "No extra settings for this module yet.", x + 14, cy + 21, MUTED, 7);
        draw(d, "Changes save automatically", x + 14, y + h - 19, 0xff777c8c, 7);
    }

    @Override public boolean mouseClicked(Click click, boolean doubleClick) {
        double mx = click.x(), my = click.y();
        int w = Math.min(1040, width - 36), h = Math.min(640, height - 36), x = (width - w) / 2, y = (height - h) / 2, navW = 176;
        int searchW = 220, searchX = x + w - searchW - 23, searchY = y + 20;
        searchFocused = mx >= searchX && mx <= searchX + searchW && my >= searchY && my <= searchY + 32;
        if (mx >= x + w - 42 && my >= y + 12 && my <= y + 48) { closeMenu(); return true; }
        int ny = y + 96;
        for (ModuleCategory category : ModuleCategory.values()) {
            if (mx >= x + 10 && mx <= x + navW - 8 && my >= ny && my <= ny + 34) { selected = category; scroll = 0; detailsModule = null; return true; }
            ny += 39;
        }
        int cx = x + navW + 22, contentW = w - navW - 44;
        int drawerW = detailsModule == null ? 0 : 254, gap = detailsModule == null ? 0 : 14;
        int gridW = contentW - drawerW - gap, columns = detailsModule == null ? 2 : 1;
        int cardW = Math.max(160, (gridW - (columns - 1) * 12) / columns), cardH = 72, cardY = y + 130;
        List<ClientModule> modules = NovaModules.all().stream().filter(m -> m.category() == selected).filter(m -> search.isBlank() || m.name().toLowerCase(Locale.ROOT).contains(search.toLowerCase(Locale.ROOT))).collect(Collectors.toList());
        int rowsVisible = Math.max(1, (h - 168) / 82), maxScroll = Math.max(0, modules.size() - rowsVisible * columns);
        scroll = Math.min(scroll, maxScroll);
        for (int i = scroll; i < Math.min(modules.size(), scroll + rowsVisible * columns); i++) {
            ClientModule module = modules.get(i); int item = i - scroll, col = item % columns, row = item / columns;
            int bx = cx + col * (cardW + 12), by = cardY + row * 82;
            if (mx < bx || mx > bx + cardW || my < by || my > by + cardH) continue;
            if (mx >= bx + cardW - 131 && mx <= bx + cardW - 80) { binding = module; searchFocused = false; return true; }
            if (mx >= bx + cardW - 69 && mx <= bx + cardW - 50) { detailsModule = detailsModule == module ? null : module; return true; }
            module.setEnabled(!module.enabled()); NovaConfig.save(); return true;
        }
        if (detailsModule != null) {
            int dx = cx + gridW + gap, cy = cardY + 59;
            if (mx >= dx + 14 && mx <= dx + 14 + 200 && my >= cy + 15 && my <= cy + 46) { binding = detailsModule; return true; }
            if (mx >= dx + 14 && mx <= dx + 14 + 200 && my >= cy - 4 && my <= cy + 15) { detailsModule.setEnabled(!detailsModule.enabled()); NovaConfig.save(); return true; }
        }
        return super.mouseClicked(click, doubleClick);
    }

    @Override public boolean keyPressed(KeyInput input) {
        int key = input.key();
        if (binding != null) {
            if (key == GLFW.GLFW_KEY_ESCAPE) { binding = null; return true; }
            binding.setKeyCode(key); binding = null; NovaConfig.save(); return true;
        }
        if (searchFocused && key == GLFW.GLFW_KEY_BACKSPACE && !search.isEmpty()) { search = search.substring(0, search.length() - 1); scroll = 0; return true; }
        if (searchFocused && key == GLFW.GLFW_KEY_A && (input.modifiers() & GLFW.GLFW_MOD_CONTROL) != 0) { search = ""; return true; }
        if (key == GLFW.GLFW_KEY_ESCAPE || key == GLFW.GLFW_KEY_RIGHT_SHIFT) { closeMenu(); return true; }
        return super.keyPressed(input);
    }

    @Override public boolean charTyped(CharInput input) {
        if (searchFocused && input.isValidChar() && search.length() < 32) { search += input.asString(); scroll = 0; return true; }
        return super.charTyped(input);
    }

    @Override public boolean mouseScrolled(double mx, double my, double horizontal, double vertical) {
        int w = Math.min(1040, width - 36), h = Math.min(640, height - 36);
        int cols = detailsModule == null ? 2 : 1, visible = Math.max(1, (h - 168) / 82) * cols;
        int count = (int) NovaModules.all().stream().filter(m -> m.category() == selected).filter(m -> search.isBlank() || m.name().toLowerCase(Locale.ROOT).contains(search.toLowerCase(Locale.ROOT))).count();
        scroll = Math.max(0, Math.min(Math.max(0, count - visible), scroll + (vertical < 0 ? 2 : -2)));
        if (cols == 2) scroll -= scroll % 2;
        return true;
    }

    private void closeMenu() { MinecraftClient.getInstance().setScreen(null); }
    private static int count(ModuleCategory category) { return (int) NovaModules.all().stream().filter(m -> m.category() == category).count(); }
    private static String categoryLabel(ModuleCategory c) { return switch (c) { case HUD -> "HUD"; case INFO -> "Dünya bilgisi"; case CHAT -> "Sohbet"; }; }
    private static String categoryGlyph(ModuleCategory c) { return switch (c) { case HUD -> "H"; case INFO -> "I"; case CHAT -> "C"; }; }
    private static String keyName(int code) { String name = GLFW.glfwGetKeyName(code, 0); return name == null ? "KEY " + code : name.toUpperCase(Locale.ROOT); }
    private void draw(DrawContext d, String text, int x, int y, int color, float size) { d.getMatrices().pushMatrix(); d.getMatrices().scale(size / 8f, size / 8f); d.drawTextWithShadow(textRenderer, Text.literal(text), Math.round(x * 8f / size), Math.round(y * 8f / size), color); d.getMatrices().popMatrix(); }
    private void drawRight(DrawContext d, String text, int right, int y, int color, float size) { draw(d, text, right - Math.round(textRenderer.getWidth(text) * size / 8f), y, color, size); }
    private void drawCentered(DrawContext d, String text, int x, int y, int w, int color, float size) { draw(d, text, x + (w - Math.round(textRenderer.getWidth(text) * size / 8f)) / 2, y, color, size); }
    private void toggle(DrawContext d, int x, int y, boolean on) { round(d, x, y, 34, 19, 9, on ? ACCENT : 0xff353a47); round(d, x + (on ? 17 : 2), y + 2, 15, 15, 8, on ? 0xff17151e : 0xffa9adba); }
    private void round(DrawContext d, int x, int y, int w, int h, int r, int color) { if (r <= 0) { d.fill(x, y, x + w, y + h, color); return; } d.fill(x + r, y, x + w - r, y + h, color); for (int i = 0; i < r; i++) { int inset = r - (int)Math.sqrt(r * r - (r - i) * (r - i)); d.fill(x + inset, y + i, x + w - inset, y + i + 1, color); d.fill(x + inset, y + h - i - 1, x + w - inset, y + h - i, color); } }
    private List<String> wrap(String text, int maxWidth, float size) { List<String> lines = new ArrayList<>(); StringBuilder line = new StringBuilder(); for (String word : text.split(" ")) { String next = line.isEmpty() ? word : line + " " + word; if (textRenderer.getWidth(next) * size / 8f > maxWidth && !line.isEmpty()) { lines.add(line.toString()); line = new StringBuilder(word); } else line = new StringBuilder(next); } if (!line.isEmpty()) lines.add(line.toString()); return lines; }
    @Override public boolean shouldPause() { return false; }
}



