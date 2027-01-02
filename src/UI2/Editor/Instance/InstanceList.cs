using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;


namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// The window of the instance editor mode (UI2 / PopupDialog): "Spawn New", a search field and the statics near
    /// the active vessel, grouped by their KK group (foldable), nearest first, with their distance.
    /// Clicking a static selects it for editing; the magnet makes it the snap target.
    /// Opened and closed by InstanceEditorToolbar (it replaces the Instance Toolbar and the Local Instances windows).
    /// </summary>
    internal class InstanceList
    {
        internal static PopupDialog dialog;
        internal static MultiOptionDialog optionDialog;
        internal static List<DialogGUIBase> content;

        internal static string windowName = "InstanceList";
        internal static string windowMessage = null;
        internal static string windowTitle = "Instances";

        internal static Rect windowRect;

        internal static float windowWidth = 420f;
        internal static float windowHeight = 100f;

        private const float listHeight = 400f;
        private const float itemHeight = 23f;
        private const float distanceWidth = 62f;
        private const float iconSize = 22f;

        internal static bool showTitle = false;
        internal static bool isModal = false;

        // default position (normalized screen coordinates) when no saved position exists
        private static Vector2 defaultPosition = new Vector2(0.15f, 0.55f);

        // the list is checked for changes every few seconds (statics move in and out of range)
        private const float refreshInterval = 2f;
        private static float lastRefresh = 0f;
        private static string lastListSignature = null;
        // set by the search field and the group fold buttons: rebuilt in the next OnUpdate
        private static bool reloadPending = false;

        // the search text and the folded groups, kept for the session
        private static string filter = "";
        private static readonly HashSet<string> foldedGroups = new HashSet<string>();

        private static UIStyle snapStyle = null;
        private static Texture2D[] foldIcons = null;


        private static void KKTitle()
        {
            content.Add(new DialogGUIHorizontalLayout(
                new DialogGUILabel("-KK-", KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUILabel(windowTitle, KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("X", delegate { InstanceEditorToolbar.Close(); }, 21f, 21.0f, true, KKStyle.DeadButtonRed)
                ));
        }


        private static void CreateContent()
        {
            if (snapStyle == null)
            {
                snapStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceSnap");
                foldIcons = new Texture2D[]
                {
                    GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/editorSectionClosed", false),
                    GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/editorSectionOpen", false)
                };
            }

            DialogGUIButton spawnButton = new DialogGUIButton("Spawn New", ModelList.Toggle, 110f, itemHeight, false);
            spawnButton.tooltipText = "Choose a model and place a new static";
            DialogGUITextInput search = new DialogGUITextInput(filter, false, 40,
                delegate (string s) { SetFilter(s); return s; }, delegate { return filter; },
                TMPro.TMP_InputField.ContentType.Standard, itemHeight);
            DialogGUIButton clearButton = new DialogGUIButton("X", delegate { SetFilter(""); }, delegate { return filter.Length > 0; }, itemHeight, itemHeight, false);
            clearButton.tooltipText = "Clear the search";
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                spawnButton,
                new DialogGUIFlexibleSpace(),
                new DialogGUILabel("Search:", KKStyle.whiteLabel),
                new DialogGUIHorizontalLayout(150f, itemHeight, 0f, new RectOffset(), TextAnchor.MiddleLeft, search),
                clearButton
                ));

            content.Add(InstancesList());
        }


        private static void SetFilter(string text)
        {
            text = (text ?? "").Trim();
            if (text == filter)
            {
                return;
            }
            filter = text;
            reloadPending = true;
        }


        /// <summary>
        /// The groups near the vessel, nearest first, each with a fold button, its name and the number of statics,
        /// then (unless folded) one row per static: launch site icon, title (selects it for editing), distance and
        /// the snap target button.
        /// </summary>
        private static DialogGUIScrollList InstancesList()
        {
            List<DialogGUIBase> list = new List<DialogGUIBase>();
            list.Add(new DialogGUIContentSizer(ContentSizeFitter.FitMode.Unconstrained, ContentSizeFitter.FitMode.PreferredSize, true));

            List<StaticInstance> instances = GetLocalInstances().Where(Matches).ToList();
            Vector3 center = ListCenter();
            var groups = instances
                .GroupBy(instance => instance.Group)
                .Select(group => new { name = group.Key, members = group.OrderBy(instance => Distance(instance, center)).ToList() })
                .OrderBy(group => Distance(group.members[0], center))
                .ToList();

            foreach (var group in groups)
            {
                string groupName = group.name;
                // a search shows all matches, also in folded groups
                bool folded = filter.Length == 0 && foldedGroups.Contains(groupName);
                DialogGUIButton fold = KKControls.IconStates(delegate { return folded ? 0 : 1; },
                    delegate { ToggleGroup(groupName); }, iconSize, foldIcons, new Color[] { Color.white, Color.white });
                fold.tooltipText = folded ? "Show the statics of " + groupName : "Hide the statics of " + groupName;
                list.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                    fold,
                    new DialogGUILabel(groupName, KKStyle.goldLabel),
                    new DialogGUIFlexibleSpace(),
                    new DialogGUILabel(group.members.Count.ToString(CultureInfo.InvariantCulture) + (group.members.Count == 1 ? " static" : " statics"), KKStyle.whiteLabel)
                    ));
                if (folded)
                {
                    continue;
                }
                foreach (StaticInstance staticInstance in group.members)
                {
                    list.Add(InstanceRow(staticInstance));
                }
            }

            if (instances.Count == 0)
            {
                list.Add(new DialogGUILabel(filter.Length > 0 ? "No statics nearby match \"" + filter + "\"" : "No statics nearby", KKStyle.whiteLabel));
            }

            var layout = new DialogGUIVerticalLayout(10, 100, 2, new RectOffset(4, 20, 4, 4), TextAnchor.UpperLeft, list.ToArray());
            return new DialogGUIScrollList(new Vector2(windowWidth - 20f, listHeight), false, true, layout);
        }


        private static DialogGUIBase InstanceRow(StaticInstance staticInstance)
        {
            // local copy for the delegates
            StaticInstance instance = staticInstance;
            List<DialogGUIBase> row = new List<DialogGUIBase> { new DialogGUISpace(iconSize) };

            Texture siteIcon = instance.hasLauchSites ? GetLaunchSiteIcon(instance.launchSite) : null;
            if (siteIcon != null)
            {
                row.Add(new DialogGUIImage(new Vector2(itemHeight, itemHeight), Vector2.zero, Color.white, siteIcon));
            }
            else
            {
                row.Add(new DialogGUISpace(itemHeight));
            }

            // the static being edited is greyed out
            DialogGUIButton selectButton = new DialogGUIButton(instance.model.title + " (" + instance.indexInGroup.ToString() + ")",
                delegate { SelectInstance(instance); }, delegate { return instance != StaticsEditorGUI.selectedObject; },
                windowWidth - 2 * iconSize - itemHeight - distanceWidth - 60f, itemHeight, false);
            selectButton.tooltipText = "Edit this static";
            row.Add(selectButton);

            row.Add(new DialogGUILabel(delegate { return DistanceText(instance); }, distanceWidth, itemHeight));

            DialogGUIButton snapButton = (snapStyle != null)
                ? KKStyle.IconButton(snapStyle, delegate { SetSnapTarget(instance); }, iconSize, iconSize)
                : new DialogGUIButton("Snap", delegate { SetSnapTarget(instance); }, 45f, itemHeight, false);
            snapButton.tooltipText = "Make this the snap target";
            KKControls.DimWhen(snapButton, delegate { return StaticsEditorGUI.instance.snapTargetInstance == instance || instance == StaticsEditorGUI.selectedObject; });
            row.Add(snapButton);

            return new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft, row.ToArray());
        }


        private static void ToggleGroup(string groupName)
        {
            if (!foldedGroups.Remove(groupName))
            {
                foldedGroups.Add(groupName);
            }
            reloadPending = true;
        }


        private static bool Matches(StaticInstance instance)
        {
            if (filter.Length == 0)
            {
                return true;
            }
            return instance.model.title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                || instance.model.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                || instance.Group.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }


        /// <summary>
        /// Where the distances are measured from: the active vessel (the editor works around it)
        /// </summary>
        private static Vector3 ListCenter()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            return (vessel != null) ? vessel.GetTransform().position : Vector3.zero;
        }


        private static float Distance(StaticInstance instance, Vector3 center)
        {
            return (instance.gameObject != null) ? Vector3.Distance(instance.position, center) : float.MaxValue;
        }


        private static string DistanceText(StaticInstance instance)
        {
            if (instance == null || instance.gameObject == null)
            {
                return "";
            }
            float distance = Distance(instance, ListCenter());
            return (distance < 1000f)
                ? Math.Round(distance).ToString(CultureInfo.InvariantCulture) + " m"
                : (distance / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km";
        }


        /// <summary>
        /// The statics on the vessel's body within KerbalKonstructs.localGroupRange of it.
        /// </summary>
        private static List<StaticInstance> GetLocalInstances()
        {
            List<StaticInstance> instances = new List<StaticInstance>();
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null)
            {
                return instances;
            }
            Vector3 vesselPosition = vessel.GetTransform().position;
            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                if (instance == null || instance.gameObject == null || instance.CelestialBody != FlightGlobals.currentMainBody)
                {
                    continue;
                }
                if (Vector3.Distance(vesselPosition, instance.position) < KerbalKonstructs.localGroupRange)
                {
                    instances.Add(instance);
                }
            }
            return instances;
        }


        /// <summary>
        /// (was LaunchSiteSelectorGUI.ShowCategory)
        /// </summary>
        private static Texture GetLaunchSiteIcon(KKLaunchSite site)
        {
            if (site == null)
            {
                return null;
            }
            return Modules.MapIconTextures.ForCategory(site.sitecategory);
        }


        #region actions

        internal static void SelectInstance(StaticInstance instance)
        {
            StaticsEditorGUI editor = StaticsEditorGUI.instance;

            InstanceEditor.CloseEditors();

            if (StaticsEditorGUI.selectedObject != null)
            {
                editor.selectedObjectPrevious = StaticsEditorGUI.selectedObject;
                StaticsEditorGUI.selectedObject.HighlightObject(Color.clear);
            }

            if (editor.snapTargetInstance == instance)
            {
                editor.snapTargetInstance = null;
            }
            KerbalKonstructs.SelectInstance(instance, false);

            instance.HighlightObject(XKCDColors.Green_Yellow);

            //Close the editor, so it's re-opened with the new instance selected. Otherwise, the editor will still show the previous instance.
            if (InstanceEditor.instance.IsOpen())
            {
                InstanceEditor.instance.Close();
            }
            InstanceEditor.instance.Open();
        }


        internal static void SetSnapTarget(StaticInstance instance)
        {
            StaticsEditorGUI editor = StaticsEditorGUI.instance;

            if (editor.snapTargetInstance != null)
            {
                editor.snapTargetInstance.HighlightObject(new Color(0, 0, 0, 0));
            }
            editor.snapTargetInstance = instance;
            instance.HighlightObject(XKCDColors.RedPink);
        }

        #endregion


        private static string GetListSignature()
        {
            System.Text.StringBuilder signature = new System.Text.StringBuilder();
            foreach (StaticInstance instance in GetLocalInstances())
            {
                signature.Append(instance.UUID).Append(':').Append(instance.Group).Append(':').Append(instance.indexInGroup).Append('|');
            }
            return signature.ToString();
        }


        private static void OnUpdate()
        {
            // the editor mode was left
            if (!EditorModeSelector.IsOpen())
            {
                InstanceEditorToolbar.Close();
                return;
            }

            if (reloadPending)
            {
                reloadPending = false;
                Reload();
                return;
            }

            // statics are added, deleted or come into range only now and then: check every few seconds
            if (Time.time - lastRefresh < refreshInterval)
            {
                return;
            }
            lastRefresh = Time.time;
            if (GetListSignature() != lastListSignature)
            {
                Reload();
            }
        }


        private static void CreateMultiOptionDialog()
        {
            windowRect = new Rect(WindowManager2.GetPosition(windowName, defaultPosition), new Vector2(windowWidth, windowHeight));
            optionDialog = new MultiOptionDialog(windowName, windowMessage, windowTitle, null, windowRect, content.ToArray());
        }


        private static void CreatePopUp()
        {
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                   new Vector2(0.5f, 0.5f), optionDialog,
                   false,
                   null, isModal);
            // allow dragging the window up to the screen border
            KKWindowDrag.Attach(dialog);
            if (!showTitle)
            {
                dialog.gameObject.GetChild("Title").SetActive(false);
            }
            dialog.dialogToDisplay.OnUpdate += OnUpdate;
            KKStyle.ApplyIconButtons(content);
            KKControls.ApplyControls(content);
            KKStyle.AttachTooltips(content);
        }


        internal static void Open()
        {
            if (dialog != null)
            {
                return;
            }
            KKStyle.Init();
            content = new List<DialogGUIBase>();
            KKTitle();
            CreateContent();
            CreateMultiOptionDialog();
            CreatePopUp();
            lastListSignature = GetListSignature();
            lastRefresh = Time.time;
        }


        internal static void Reload()
        {
            if (dialog != null)
            {
                WindowManager2.SavePosition(dialog);
                dialog.Dismiss();
            }
            dialog = null;
            optionDialog = null;
            Open();
        }


        internal static void Close()
        {
            if (dialog != null)
            {
                WindowManager2.SavePosition(dialog);
                dialog.Dismiss();
            }
            dialog = null;
            optionDialog = null;
            lastListSignature = null;
            reloadPending = false;
        }


        internal static bool isOpen
        {
            get
            {
                return (dialog != null);
            }
        }

        internal static bool IsOpen()
        {
            return (dialog != null);
        }
    }
}
