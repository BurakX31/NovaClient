package dev.nova.client;
import net.fabricmc.api.ClientModInitializer;
public final class NovaClient implements ClientModInitializer { public void onInitializeClient(){NovaModules.registerDefaults();NovaConfig.load();NovaClientHooks.register();} }
