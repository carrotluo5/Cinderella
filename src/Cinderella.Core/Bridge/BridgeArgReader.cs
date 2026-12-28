using System.Collections.Generic;
using System.Text.Json;
using KitBridgeArgReader = LauncherKit.Core.Bridge.BridgeArgReader;

namespace Cinderella.Core.Bridge
{
    public static class BridgeArgReader
    {
        public static string RequireString(JsonElement? el, string key) =>
            KitBridgeArgReader.RequireString(el, key);

        public static string GetString(JsonElement? el, string key) =>
            KitBridgeArgReader.GetString(el, key);

        public static bool? GetBool(JsonElement? el, string key) =>
            KitBridgeArgReader.GetBool(el, key);

        public static int? GetInt(JsonElement? el, string key) =>
            KitBridgeArgReader.GetInt(el, key);

        public static List<string> GetStringList(JsonElement? el, string key) =>
            KitBridgeArgReader.GetStringList(el, key);
    }
}
