using KerbalKonstructs.Core;
using System.Collections.Generic;
using UnityEngine;
using System.IO;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Saved window positions and the open KK windows.
    /// A window's position is saved relative to the screen edge it is nearest to (ScreenAnchor), with its size, so a
    /// window at the right edge opens there again at any resolution. The pivot position (a fraction of the screen) is
    /// saved as well: it is what SpawnPopupDialog takes, and what older versions of KK read.
    /// WindowPositions.cfg in KerbalKonstructs/PluginData:
    ///   Position { name = InstanceEditor  position = 0.8,0.6  anchor = 1,20,1,35  size = 340,420 }
    /// </summary>
    internal static class WindowManager2
    {
        private static readonly string storagePath = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KerbalKonstructs/PluginData");
        private static readonly string storageFile = Path.Combine(storagePath, "WindowPositions.cfg");
        // older versions wrote the file next to PluginData because of a missing path separator
        private static readonly string oldStorageFile = storagePath + "WindowPositions.cfg";

        private class SavedWindow
        {
            // the pivot as a fraction of the screen
            internal Vector2 position = new Vector2(0.5f, 0.5f);
            internal bool hasAnchor = false;
            internal ScreenAnchor anchor;
            // the window's size on screen in pixels, when it was saved
            internal Vector2 size = Vector2.zero;
        }

        private static readonly Dictionary<string, SavedWindow> saved = new Dictionary<string, SavedWindow>();
        // the position each window asks for when nothing is saved (GetPosition): where Reset puts open windows
        private static readonly Dictionary<string, Vector2> defaults = new Dictionary<string, Vector2>();
        // the open windows
        private static readonly HashSet<KKWindowPlacement> openWindows = new HashSet<KKWindowPlacement>();


        #region open windows

        internal static void Register(KKWindowPlacement placement)
        {
            openWindows.Add(placement);
        }


        internal static void Unregister(KKWindowPlacement placement)
        {
            openWindows.Remove(placement);
        }

        #endregion


        #region positions

        /// <summary>
        /// Keeps where the window is, for the next time it opens: where KK keeps it (KKWindowPlacement), else where it
        /// is on screen
        /// </summary>
        internal static void SavePosition(PopupDialog dialog)
        {
            if (dialog == null || dialog.dialogToDisplay == null)
            {
                return;
            }

            SavedWindow window = new SavedWindow();
            KKWindowPlacement placement = dialog.GetComponent<KKWindowPlacement>();
            if (placement != null)
            {
                window.position = placement.PivotFraction;
                window.hasAnchor = placement.TryGetAnchor(out window.anchor, out window.size);
            }
            else
            {
                window.position = KKWindowPlacement.ScreenFraction(dialog.RTrf);
            }
            window.position.x = Mathf.Clamp01(window.position.x);
            window.position.y = Mathf.Clamp01(window.position.y);
            saved[dialog.dialogToDisplay.name] = window;
        }


        internal static Vector2 GetPosition(string name)
        {
            return GetPosition(name, new Vector2(0.5f, 0.5f));
        }


        /// <summary>
        /// Where the window opens (its pivot as a fraction of the screen, for SpawnPopupDialog): the saved position,
        /// else defaultPosition. KKWindowPlacement then puts it exactly at its saved anchor.
        /// </summary>
        internal static Vector2 GetPosition(string name, Vector2 defaultPosition)
        {
            defaults[name] = defaultPosition;
            if (!saved.TryGetValue(name, out SavedWindow window))
            {
                Log.Normal("Window not found: " + name);
                return defaultPosition;
            }
            if (window.hasAnchor && window.size.x >= 1f && window.size.y >= 1f)
            {
                // the window's center at its anchor, with the size it had (KSP's dialog pivot is its center)
                window.anchor.ToRect(window.size.x, window.size.y, Screen.width, Screen.height, out float x, out float y);
                return new Vector2(Mathf.Clamp01((x + window.size.x / 2f) / Screen.width), Mathf.Clamp01((y + window.size.y / 2f) / Screen.height));
            }
            return window.position;
        }


        /// <summary>
        /// The saved anchor of a window (false: none saved, or by an older version of KK)
        /// </summary>
        internal static bool TryGetAnchor(string name, out ScreenAnchor anchor)
        {
            if (!string.IsNullOrEmpty(name) && saved.TryGetValue(name, out SavedWindow window) && window.hasAnchor)
            {
                anchor = window.anchor;
                return true;
            }
            anchor = new ScreenAnchor();
            return false;
        }


        /// <summary>
        /// Forgets all saved window positions (also in WindowPositions.cfg): every window opens at its default
        /// position again. Open windows move there now.
        /// </summary>
        internal static void ResetPositions()
        {
            saved.Clear();
            SavePresets();
            foreach (KKWindowPlacement placement in openWindows)
            {
                if (placement == null)
                {
                    continue;
                }
                Vector2 position = (placement.WindowName != null && defaults.TryGetValue(placement.WindowName, out Vector2 value)) ? value : new Vector2(0.5f, 0.5f);
                placement.MoveToFraction(position);
            }
            Log.Normal("Window positions reset");
        }

        #endregion


        #region file

        internal static void Initialize()
        {
            KKStyle.Init();
            LoadPresets();
            Log.Normal("UI2.WindowManager2 initialized");
        }


        internal static void SavePresets()
        {
            ConfigNode positionsNode = new ConfigNode("WindowPositions");

            foreach (var entry in saved)
            {
                SavedWindow window = entry.Value;
                ConfigNode node = positionsNode.AddNode("Position");
                node.AddValue("name", entry.Key);
                node.AddValue("position", new Vector2(Mathf.Clamp01(window.position.x), Mathf.Clamp01(window.position.y)));
                if (window.hasAnchor)
                {
                    node.AddValue("anchor", window.anchor.ToString());
                    node.AddValue("size", window.size);
                }
            }

            if (!Directory.Exists(storagePath))
            {
                Log.Normal("Creating Directory: " + storagePath);
                Directory.CreateDirectory(storagePath);
            }
            ConfigNode masterNode = new ConfigNode("Master");
            masterNode.AddNode(positionsNode);
            masterNode.Save(storageFile);
        }


        internal static void LoadPresets()
        {
            saved.Clear();
            string fileToLoad = storageFile;
            if (!File.Exists(fileToLoad))
            {
                // fall back to the file written by older versions
                fileToLoad = oldStorageFile;
            }
            if (!File.Exists(fileToLoad))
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
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }
                SavedWindow window = new SavedWindow();
                if (node.HasValue("position"))
                {
                    Vector2 position = ConfigNode.ParseVector2(node.GetValue("position"));
                    window.position = new Vector2(Mathf.Clamp01(position.x), Mathf.Clamp01(position.y));
                }
                if (ScreenAnchor.TryParse(node.GetValue("anchor"), out ScreenAnchor anchor) && node.HasValue("size"))
                {
                    window.anchor = anchor;
                    window.size = ConfigNode.ParseVector2(node.GetValue("size"));
                    window.hasAnchor = window.size.x >= 1f && window.size.y >= 1f;
                }
                saved[name] = window;
            }
        }

        #endregion
    }
}
