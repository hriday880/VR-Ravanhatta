import bpy
import importlib.util
import os
import socket
import sys
import threading
import time
import traceback

LOG_PATH = "/Users/admin/Downloads/vr ravanhatta/blender_mcp_boot.log"


def log(msg):
    with open(LOG_PATH, "a", encoding="utf-8") as f:
        f.write(msg + "\n")
    print(msg, flush=True)


with open(LOG_PATH, "w", encoding="utf-8") as f:
    f.write("Starting start_blender_mcp.py (background pump mode)\n")

ADDON_PATHS = [
    "/Users/admin/Library/Application Support/Blender/4.2/scripts/addons/addon.py",
    "/Users/admin/Downloads/vr ravanhatta/blender-mcp/addon.py",
]


def load_addon_module():
    addon_mod = sys.modules.get("addon")
    if addon_mod is None:
        addon_path = next((p for p in ADDON_PATHS if os.path.exists(p)), None)
        if not addon_path:
            raise FileNotFoundError("Could not find blender-mcp addon.py")
        log(f"Loading addon from {addon_path}")
        spec = importlib.util.spec_from_file_location("addon", addon_path)
        addon_mod = importlib.util.module_from_spec(spec)
        sys.modules["addon"] = addon_mod
        spec.loader.exec_module(addon_mod)
    if not hasattr(bpy.types.Scene, "blendermcp_port"):
        addon_mod.register()
        log("Registered addon")
    return addon_mod


def patch_screenshot(server):
    orig_screenshot = server.get_viewport_screenshot

    def headless_or_viewport_screenshot(max_size=800, filepath=None, format="png"):
        if not bpy.app.background and bpy.context.screen is not None:
            return orig_screenshot(max_size=max_size, filepath=filepath, format=format)
        if not filepath:
            return {"error": "No filepath provided"}
        try:
            scene = bpy.context.scene
            os.makedirs(os.path.dirname(filepath), exist_ok=True)
            scene.render.engine = "CYCLES"
            scene.cycles.device = "CPU"
            scene.cycles.samples = 16
            scene.render.resolution_x = int(max_size)
            scene.render.resolution_y = int(max_size)
            scene.render.resolution_percentage = 100
            scene.render.image_settings.file_format = format.upper()
            scene.render.filepath = filepath
            bpy.ops.render.render(write_still=True)
            return {
                "filepath": filepath,
                "width": int(max_size),
                "height": int(max_size),
                "method": "cycles_cpu",
            }
        except Exception as exc:
            log(f"headless screenshot error: {exc}\n{traceback.format_exc()}")
            return {"error": str(exc)}

    server.get_viewport_screenshot = headless_or_viewport_screenshot


def main():
    addon_mod = load_addon_module()
    scene = getattr(bpy.context, "scene", None)
    if scene is not None:
        scene.blendermcp_port = 9876
        scene.blendermcp_auto_start_server = True

    server = addon_mod.BlenderMCPServer(host="127.0.0.1", port=9876)
    bpy.types.blendermcp_server = server
    patch_screenshot(server)

    server.running = True
    server.socket = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    server.socket.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    server.socket.bind((server.host, server.port))
    server.socket.listen(5)
    server.server_thread = threading.Thread(target=server._server_loop, daemon=True)
    server.server_thread.start()

    if scene is not None:
        scene.blendermcp_server_running = True

    log(f"BlenderMCP server listening on {server.host}:{server.port}")

    while server.running:
        server._drain_command_queue()
        time.sleep(0.05)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        log(f"Fatal error in start_blender_mcp.py: {exc}\n{traceback.format_exc()}")
        raise
