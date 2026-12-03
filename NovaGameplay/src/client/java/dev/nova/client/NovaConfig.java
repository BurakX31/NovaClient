package dev.nova.client;
import com.google.gson.*;import net.fabricmc.loader.api.FabricLoader;import java.io.*;import java.nio.file.*;
public final class NovaConfig {
 private static final Path FILE=FabricLoader.getInstance().getConfigDir().resolve("nova.json");private NovaConfig(){}
 public static void load(){if(!Files.exists(FILE))return;try(Reader r=Files.newBufferedReader(FILE)){JsonObject mods=JsonParser.parseReader(r).getAsJsonObject().getAsJsonObject("modules");if(mods==null)return;for(ClientModule m:NovaModules.all()){JsonObject v=mods.getAsJsonObject(m.name());if(v==null)continue;if(v.has("enabled"))m.setEnabled(v.get("enabled").getAsBoolean());if(v.has("keyCode"))m.setKeyCode(v.get("keyCode").getAsInt());}}catch(Exception e){System.err.println("[Nova] Config load failed: "+e.getMessage());}}
 public static void save(){JsonObject root=new JsonObject(),mods=new JsonObject();for(ClientModule m:NovaModules.all()){JsonObject v=new JsonObject();v.addProperty("enabled",m.enabled());v.addProperty("keyCode",m.keyCode());mods.add(m.name(),v);}root.add("modules",mods);try{Files.createDirectories(FILE.getParent());try(Writer w=Files.newBufferedWriter(FILE)){new GsonBuilder().setPrettyPrinting().create().toJson(root,w);}}catch(IOException e){System.err.println("[Nova] Config save failed: "+e.getMessage());}}
}
