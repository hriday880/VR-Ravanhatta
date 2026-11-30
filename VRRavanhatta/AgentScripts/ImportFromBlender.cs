using System;
using System.Threading.Tasks;
using MCPForUnity.Editor.Helpers;
using MCPForUnity.Editor.Tools.Blender;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ImportFromBlender
{
    public static async Task<string> Run()
    {
        BlenderBridgePrefs.ForkPath = "/Users/admin/Downloads/vr ravanhatta/blender-mcp";
        BlenderBridgePrefs.Host = "127.0.0.1";
        BlenderBridgePrefs.Port = 9876;

        var report = new JObject();

        object statusRes = await BlenderBridgeTool.HandleCommand(new JObject
        {
            ["action"] = "status"
        });
        report["status"] = JObject.FromObject(statusRes);

        object ravRes = await BlenderBridgeTool.HandleCommand(new JObject
        {
            ["action"] = "import_model",
            ["object_names"] = new JArray("Ravanhatta"),
            ["name"] = "Ravanhatta",
            ["format"] = "fbx",
            ["target_size"] = 0.78f,
            ["place_in_scene"] = true,
            ["save_prefab"] = true,
            ["output_folder"] = "Assets/Models",
            ["position"] = new JArray(0f, 1.05f, 0.45f)
        });
        report["ravanhatta"] = JObject.FromObject(ravRes);

        object bowRes = await BlenderBridgeTool.HandleCommand(new JObject
        {
            ["action"] = "import_model",
            ["object_names"] = new JArray("Gaj_Bow"),
            ["name"] = "Gaj_Bow",
            ["format"] = "fbx",
            ["target_size"] = 0.62f,
            ["place_in_scene"] = true,
            ["save_prefab"] = true,
            ["output_folder"] = "Assets/Models",
            ["position"] = new JArray(0.24f, 1.15f, 0.42f)
        });
        report["gaj_bow"] = JObject.FromObject(bowRes);

        object cmpRes = await BlenderBridgeTool.HandleCommand(new JObject
        {
            ["action"] = "compare_screenshot",
            ["game_object"] = "Ravanhatta",
            ["output_folder"] = "Assets/Screenshots"
        });
        report["compare_screenshot"] = JObject.FromObject(cmpRes);

        EditorSceneManager.SaveOpenScenes();
        return report.ToString(Formatting.Indented);
    }
}
