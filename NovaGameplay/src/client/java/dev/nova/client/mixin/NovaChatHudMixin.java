package dev.nova.client.mixin;

import dev.nova.client.ClientModule;
import dev.nova.client.NovaModules;
import net.minecraft.client.MinecraftClient;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.gui.PlayerSkinDrawer;
import net.minecraft.client.gui.hud.ChatHud;
import net.minecraft.client.gui.hud.ChatHudLine;
import net.minecraft.client.font.TextRenderer;
import net.minecraft.client.network.PlayerListEntry;
import net.minecraft.text.OrderedText;
import net.minecraft.text.Style;
import org.spongepowered.asm.mixin.Final;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.Shadow;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

import java.util.List;

@Mixin(ChatHud.class)
public abstract class NovaChatHudMixin {
    @Shadow @Final private List<ChatHudLine.Visible> visibleMessages;
    @Shadow private int scrolledLines;

    @Inject(method = "render", at = @At("HEAD"))
    private void nova$makeRoomForHeads(DrawContext context, TextRenderer textRenderer, int currentTick,
                                       int mouseX, int mouseY, boolean focused, boolean chatOpen,
                                       CallbackInfo ci) {
        if (chatHeadsEnabled()) {
            context.getMatrices().pushMatrix();
            context.getMatrices().translate(10.0F, 0.0F);
        }
    }

    @Inject(method = "render", at = @At("TAIL"))
    private void nova$drawChatHeads(DrawContext context, TextRenderer textRenderer, int currentTick,
                                    int mouseX, int mouseY, boolean focused, boolean chatOpen,
                                    CallbackInfo ci) {
        MinecraftClient client = MinecraftClient.getInstance();
        if (!chatHeadsEnabled()) return;
        context.getMatrices().popMatrix();
        if (client.getNetworkHandler() == null) return;

        int rows = Math.min(client.inGameHud.getChatHud().getVisibleLineCount(), visibleMessages.size() - scrolledLines);
        int maxY = context.getScaledWindowHeight();
        for (int row = 0; row < rows; row++) {
            ChatHudLine.Visible line = visibleMessages.get(row + scrolledLines);
            String plain = flatten(line.content()).toLowerCase(java.util.Locale.ROOT);
            PlayerListEntry sender = client.getNetworkHandler().getPlayerList().stream()
                    .filter(entry -> plain.contains(entry.getProfile().name().toLowerCase(java.util.Locale.ROOT)))
                    .findFirst().orElse(null);
            if (sender == null) continue;
            int y = maxY - 40 - row * 9;
            if (y < 0) continue;
            PlayerSkinDrawer.draw(context, sender.getSkinTextures(), 0, y, 8);
        }
    }

    private static boolean chatHeadsEnabled() {
        return NovaModules.find("Chat Heads").map(ClientModule::enabled).orElse(false);
    }

    private static String flatten(OrderedText text) {
        StringBuilder result = new StringBuilder();
        text.accept((index, style, codePoint) -> {
            result.appendCodePoint(codePoint);
            return true;
        });
        return result.toString();
    }
}
