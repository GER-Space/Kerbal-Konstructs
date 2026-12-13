using KerbalKonstructs.Core;
using System.Collections.Generic;
using UnityEngine;
using System.IO;

namespace KerbalKonstructs.UI2
{
    internal static class WindowManager2
    {
        private static readonly string storagePath = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KerbalKonstructs/PluginData");
        private static readonly string storageFile = Path.Combine(storagePath, "WindowPositions.cfg");
        // older versions wrote the file next to PluginData because of a missing path separator
        private static readonly string oldStorageFile = storagePath + "WindowPositions.cfg";

        private static Dictionary<string, Vector2> lastPositions = new Dictionary<string, Vector2>();


        /// <summary>
        /// Keeps where the window is (its pivot, as a fraction of the screen), for the next time it opens: the position
        /// KK keeps it at (KKWindowPlacement), else where it is on screen
        /// </summary>
        internal static void SavePosition(PopupDialog dialog)
        {
            if (dialog == null || dialog.dialogToDisplay == null)
            {
                return;
            }

            KKWindowPlacement placement = dialog.GetComponent<KKWindowPlacement>();
            Vector2 position = (placement != null) ? placement.Fraction : KKWindowPlacement.ScreenFraction(dialog.RTrf);
            position.x = Mathf.Clamp01(position.x);
            position.y = Mathf.Clamp01(position.y);
            lastPositions[dialog.dialogToDisplay.name] = position;
        }


        /// <summary>
        /// Forgets all saved window positions (also in WindowPositions.cfg): every window opens at its default
        /// position again. A window that is open keeps its place until it is closed (then its position is saved again).
        /// </summary>
        internal static void ResetPositions()
        {
            lastPositions.Clear();
            SavePresets();
            Log.Normal("Window positions reset");
        }


        internal static Vector2 GetPosition(string name)
        {
            return GetPosition(name, new Vector2(0.5f, 0.5f));
        }


        internal static Vector2 GetPosition(string name, Vector2 defaultPosition)
        {

            if (lastPositions.ContainsKey(name))
            {
                return lastPositions[name];
            }
            else
            {
                Log.Normal("Window not found: " + name);
                return defaultPosition;
            }
        }


        internal static void Initialize()
        {
            KKStyle.Init();
            LoadPresets();
            Log.Normal("UI2.WindowManager2 initialized");
        }


        internal static void SavePresets()
        {
            ConfigNode positionsNode = new ConfigNode("WindowPositions");

            //Log.Normal("");
            foreach (var pos in lastPositions)
            {
                Vector2 position = pos.Value;
                position.x = Mathf.Clamp01(position.x);
                position.y = Mathf.Clamp01(position.y);
                ConfigNode node = positionsNode.AddNode("Position");
                node.AddValue("name", pos.Key);
                node.AddValue("position", position);
                Log.Normal("Saving: " + pos.Key + " : " + pos.Value);
            }

            if (!System.IO.Directory.Exists(storagePath))
            {
                Log.Normal("Creating Directory: " + storagePath);
                System.IO.Directory.CreateDirectory(storagePath);

            }
            ConfigNode masterNode = new ConfigNode("Master");
            masterNode.AddNode(positionsNode);
            masterNode.Save(storageFile);
        }


        internal static void LoadPresets()
        {
            lastPositions.Clear();
            string fileToLoad = storageFile;
            if (!System.IO.File.Exists(fileToLoad))
            {
                // fall back to the file written by older versions
                fileToLoad = oldStorageFile;
            }
            if (!System.IO.File.Exists(fileToLoad))
            {
                Log.Normal("No file found");
                return;
            }

            ConfigNode loadedNode = ConfigNode.Load(fileToLoad);
            ConfigNode positionsNode = (loadedNode != null) ? loadedNode.GetNode("WindowPositions") : null;
            if (positionsNode == null)
            {
                Log.Normal("No Node Found");
                return;
            }
            foreach (ConfigNode node in positionsNode.GetNodes("Position"))
            {
                string name = node.GetValue("name");
                Vector2 position = ConfigNode.ParseVector2(node.GetValue("position"));
                position.x = Mathf.Clamp01(position.x);
                position.y = Mathf.Clamp01(position.y);
                Log.Normal("loading: " + name + " : " + position.ToString());
                lastPositions.Add(name, position);
            }

        }


    }
}
