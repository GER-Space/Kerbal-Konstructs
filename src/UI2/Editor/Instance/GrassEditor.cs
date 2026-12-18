using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Grass Editor: edits the GrassColor2 / KKTerrain module(s) of the static selected in the Instance editor.
    /// KKTerrain: the grass shows the terrain color at the static's position; setting a color here (or a preset) turns on
    /// overwrite_color, the "Terrain color" switch turns it off again. The grass textures are the planet's there.
    /// The texture rows are buttons that open the TexturePicker (pictures in a 3 x 3 grid);
    /// the grayscale / random options are on/off switches. Changes apply at once.
    /// </summary>
    internal class GrassEditor : KKEditorWindow
    {
        private static GrassEditor _instance = null;
        internal static GrassEditor instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new GrassEditor();
                }
                return _instance;
            }
        }

        protected override string WindowName => "GrassEditor";
        protected override string WindowTitle => "Grass Editor";
        protected override float WindowWidth => 380f;
        protected override Vector2 DefaultPosition => new Vector2(0.55f, 0.5f);

        private const float textureButtonWidth = 200f;
        private const float colorFieldWidth = 150f;

        internal static StaticInstance staticInstance = null;
        internal static GrassColor2 selectedMod = null;

        private static UIStyle undoStyle = null;
        private static UIStyle redoStyle = null;

        // the folded sections, kept for the session
        private static bool showGrass = true;
        private static bool showMask = true;
        private static bool showTarmac = true;
        private static bool showThird = false;
        private static bool showFourth = false;

        // undo / redo of the selected grass mesh's settings; the saved settings of every grass mesh edited in this
        // session (for the "unsaved" mark of its static)
        private KKUndoHistory<GrassState> history = null;
        private static readonly KKSavedStates<GrassColor2, GrassState> savedStates =
            new KKSavedStates<GrassColor2, GrassState>(GrassState.Capture, GrassState.Same, delegate (GrassColor2 mod) { return mod != null && mod.gameObject != null; });


        #region Window handling (static API used by the Instance editor)

        internal static void Open()
        {
            StaticInstance instanceToEdit = InstanceEditor.selectedInstance;
            if (instanceToEdit == null || instanceToEdit.mesh == null)
            {
                return;
            }
            GrassColor2[] mods = instanceToEdit.mesh.GetComponents<GrassColor2>();
            if (mods.Length == 0)
            {
                Log.UserError("No Grass Mod Found");
                return;
            }
            instance.DismissDialog();
            staticInstance = instanceToEdit;
            staticInstance.HighlightObject(Color.clear);
            selectedMod = mods[0];
            foreach (GrassColor2 mod in mods)
            {
                savedStates.Remember(mod);
            }
            instance.ResetHistory();
            instance.Build();
        }


        internal static void CloseWindow()
        {
            instance.Close();
        }


        internal static bool isOpen => (_instance != null && _instance.IsOpen());


        internal static void Toggle()
        {
            if (isOpen)
            {
                CloseWindow();
            }
            else
            {
                Open();
            }
        }


        public override void Close()
        {
            if (InstanceEditor.instance.IsOpen() && staticInstance != null && InstanceEditor.selectedInstance == staticInstance)
            {
                staticInstance.HighlightObject(XKCDColors.Green_Yellow);
            }
            TexturePicker.CloseWindow();
            ColorSelector.Close();
            DismissDialog();
        }


        protected override void OnUpdate()
        {
            // close with the Instance editor, or when another static is selected there
            if (!InstanceEditor.instance.IsOpen() || staticInstance != InstanceEditor.selectedInstance || selectedMod == null)
            {
                Close();
                return;
            }
            if (history != null)
            {
                history.Poll();
            }
        }

        #endregion


        #region Content

        protected override void CreateContent()
        {
            if (undoStyle == null)
            {
                undoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceUndo");
                redoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceRedo");
            }

            // the static, undo and redo
            DialogGUIButton undoButton = IconOrTextButton(undoStyle, "Undo", "Undo the last grass change (Ctrl+Z)", Undo);
            DialogGUIButton redoButton = IconOrTextButton(redoStyle, "Redo", "Redo (Ctrl+Y)", Redo);
            KKControls.DimWhen(undoButton, delegate { return history == null || !history.CanUndo; });
            KKControls.DimWhen(redoButton, delegate { return history == null || !history.CanRedo; });
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                GoldLabel(delegate { return (staticInstance == null) ? "" : staticInstance.model.title + " (" + staticInstance.indexInGroup.ToString() + ")"; }),
                new DialogGUIFlexibleSpace(),
                Label(delegate { return InstanceEditor.HasUnsavedChanges(staticInstance) ? "unsaved" : ""; }),
                undoButton, redoButton
                ));

            // more than one grass mesh: choose which one to edit
            GrassColor2[] mods = staticInstance.mesh.GetComponents<GrassColor2>();
            if (mods.Length > 1)
            {
                List<DialogGUIBase> meshButtons = new List<DialogGUIBase> { Label("Mesh:"), new DialogGUIFlexibleSpace() };
                foreach (GrassColor2 mod in mods)
                {
                    GrassColor2 thisMod = mod;
                    meshButtons.Add(new DialogGUIButton(thisMod.GrassMeshName, delegate { SelectGrass(thisMod); }, delegate { return selectedMod != thisMod; }, 90f, itemHeight, false));
                }
                content.Add(new DialogGUIHorizontalLayout(meshButtons.ToArray()));
            }

            // which shader draws the selected mesh (switching respawns the instance)
            content.Add(SwitchRow("Terrain shader:", delegate { return selectedMod is KKTerrain; }, SwitchShader,
                "On: the KK terrain shader blends the grass into the planet's terrain. Off: the grass shader with its own textures."));

            bool terrain = selectedMod is KKTerrain;

            // the ground (black areas of the blend mask)
            Separator();
            List<DialogGUIBase> grassRows = new List<DialogGUIBase>();
            if (terrain)
            {
                grassRows.Add(SwitchRow("Terrain color:", delegate { KKTerrain t = selectedMod as KKTerrain; return t != null && !t.OverwriteColor; },
                    delegate (bool v) { KKTerrain t = selectedMod as KKTerrain; if (t != null) { t.SetOverwriteColor(!v); } },
                    "On: the grass takes the color of the terrain at the static. Off: the color below."));
            }
            DialogGUIButton surfaceButton = new DialogGUIButton("Surface", PickSurfaceColor, 60f, itemHeight, false);
            surfaceButton.tooltipText = "Use the color of the terrain below the static";
            grassRows.Add(ColorRow("Grass color:", delegate { return ShownGrassColor(selectedMod); }, delegate (Color c) { if (!SameColor(c, ShownGrassColor(selectedMod))) { selectedMod.grassColor = c; selectedMod.OnUserColorChange(); } }, surfaceButton));
            if (terrain)
            {
                Func<bool> own = delegate { KKTerrain t = selectedMod as KKTerrain; return t != null && t.OwnTextures; };
                grassRows.Add(SwitchRow("Own texture:", own,
                    delegate (bool v) { KKTerrain t = selectedMod as KKTerrain; if (t != null) { t.SetOwnTextures(v); } RefreshVisibility(); },
                    "On: the texture below, laid out like the terrain (in meters, whatever the model's size). Off: the planet's textures."));
                grassRows.Add(ShowWhen(delegate { return !own(); },
                    new DialogGUIHorizontalLayout(Label("Grass textures:"), new DialogGUIFlexibleSpace(), Label("the planet's"))));
                grassRows.Add(ShowWhen(own,
                    TextureRow("Texture:", "Grass Texture", TextureUsage.Texture, delegate { return selectedMod.nearGrassTextureName; }, delegate (string t) { selectedMod.nearGrassTextureName = t; }),
                    new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                        Label("Size:"), SmallFloatField(delegate { KKTerrain t = selectedMod as KKTerrain; return t != null ? t.own_texture_size : 1f; },
                            delegate (float v) { KKTerrain t = selectedMod as KKTerrain; if (t != null && v > 0f) { t.own_texture_size = v; } }),
                        new DialogGUIFlexibleSpace(),
                        Label("Far size:"), SmallFloatField(delegate { KKTerrain t = selectedMod as KKTerrain; return t != null ? t.own_texture_far_size : 1f; },
                            delegate (float v) { KKTerrain t = selectedMod as KKTerrain; if (t != null && v > 0f) { t.own_texture_far_size = v; } }))));
                grassRows.Add(ShowWhen(own, Label("Size: 1 = like the planet's ground texture, 2 = twice as large. Far size: low and medium terrain quality only.")));
            }
            else
            {
                grassRows.Add(TextureRow("Near texture:", "Near Grass Texture", TextureUsage.Texture, delegate { return selectedMod.nearGrassTextureName; }, delegate (string t) { selectedMod.nearGrassTextureName = t; }));
                grassRows.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                    Label("Tiling:"), SmallFloatField(delegate { return selectedMod.nearGrassTiling; }, delegate (float v) { selectedMod.nearGrassTiling = v; }),
                    new DialogGUIFlexibleSpace(),
                    Label("Gray:"), KKControls.Switch(delegate { return selectedMod.nearGrassTextureGray; }, delegate (bool v) { selectedMod.nearGrassTextureGray = v; selectedMod.ApplySettings(); })));
                grassRows.Add(TextureRow("Far texture:", "Far Grass Texture", TextureUsage.Texture, delegate { return selectedMod.farGrassTextureName; }, delegate (string t) { selectedMod.farGrassTextureName = t; }));
                grassRows.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                    Label("Tiling:"), SmallFloatField(delegate { return selectedMod.farGrassTiling; }, delegate (float v) { selectedMod.farGrassTiling = v; }),
                    new DialogGUIFlexibleSpace(),
                    Label("Gray:"), KKControls.Switch(delegate { return selectedMod.farGrassTextureGray; }, delegate (bool v) { selectedMod.farGrassTextureGray = v; selectedMod.ApplySettings(); })));
                grassRows.Add(TextRow("Far from (m):", delegate { return selectedMod.farGrassBlendDistance.ToString(CultureInfo.InvariantCulture); },
                    delegate (string s) { float value; if (TryParseFloat(s, out value)) { selectedMod.farGrassBlendDistance = value; selectedMod.ApplySettings(); } }, 10, numberWidth));
            }
            AddSection("Grass (mask black)", delegate { return showGrass; }, delegate (bool open) { showGrass = open; },
                delegate { return (terrain && !((KKTerrain)selectedMod).OverwriteColor) ? "terrain color" : ConfigNode.WriteColor(ShownGrassColor(selectedMod)); },
                grassRows.ToArray());

            // the blend mask: which layer goes where
            DialogGUIButton reloadButton = new DialogGUIButton("Reload", ReloadBlendMask, 60f, itemHeight, false);
            reloadButton.tooltipText = "Load the blend mask file again (after editing it outside of KSP)";
            AddSection("Blend mask", delegate { return showMask; }, delegate (bool open) { showMask = open; },
                delegate { return TexturePicker.ShortName(selectedMod.blendMaskTextureName); },
                new DialogGUIHorizontalLayout(
                    Label("Mask:"),
                    new DialogGUIFlexibleSpace(),
                    TextureButton("Blend Mask", TextureUsage.BlendMask, delegate { return selectedMod.blendMaskTextureName; }, delegate (string t) { selectedMod.blendMaskTextureName = t; }, textureButtonWidth - 64f),
                    reloadButton
                    ),
                new DialogGUIHorizontalLayout(Label("Red: tarmac, green: third, blue: fourth texture")));

            // the layers on the mask
            AddSection("Tarmac (mask red)", delegate { return showTarmac; }, delegate (bool open) { showTarmac = open; },
                delegate { return LayerSummary(selectedMod.tarmacTextureName, selectedMod.tarmacColor); },
                TextureRow("Texture:", "Tarmac Texture", TextureUsage.Texture, delegate { return selectedMod.tarmacTextureName; }, delegate (string t) { selectedMod.tarmacTextureName = t; }),
                ColorRow("Color:", delegate { return selectedMod.tarmacColor; }, delegate (Color c) { selectedMod.tarmacColor = c; }),
                new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                    Label("Tiling U:"),
                    TextField(delegate { return selectedMod.tarmacTiling.x.ToString(CultureInfo.InvariantCulture); }, delegate (string s) { float u; if (TryParseFloat(s, out u)) { selectedMod.tarmacTiling = new Vector2(u, selectedMod.tarmacTiling.y); selectedMod.ApplySettings(); } }, 10, 60f),
                    new DialogGUIFlexibleSpace(),
                    Label("V:"),
                    TextField(delegate { return selectedMod.tarmacTiling.y.ToString(CultureInfo.InvariantCulture); }, delegate (string s) { float v; if (TryParseFloat(s, out v)) { selectedMod.tarmacTiling = new Vector2(selectedMod.tarmacTiling.x, v); selectedMod.ApplySettings(); } }, 10, 60f)
                    ),
                TwoSwitchRow(
                    "Random:", delegate { return selectedMod.tarmacTileRandom; }, delegate (bool v) { selectedMod.tarmacTileRandom = v; selectedMod.ApplySettings(); },
                    "Gray:", delegate { return selectedMod.tarmacTextureGray; }, delegate (bool v) { selectedMod.tarmacTextureGray = v; selectedMod.ApplySettings(); }));

            AddSection("Third texture (mask green)", delegate { return showThird; }, delegate (bool open) { showThird = open; },
                delegate { return LayerSummary(selectedMod.thirdTextureName, selectedMod.thirdTextureColor); },
                LayerRows("Third Texture", terrain,
                    delegate { return selectedMod.thirdTextureName; }, delegate (string t) { selectedMod.thirdTextureName = t; },
                    delegate { return selectedMod.thirdTextureColor; }, delegate (Color c) { selectedMod.thirdTextureColor = c; },
                    delegate { return selectedMod.thirdTextureTiling; }, delegate (float v) { selectedMod.thirdTextureTiling = v; },
                    delegate { return selectedMod.thirdTextureTileRandom; }, delegate (bool v) { selectedMod.thirdTextureTileRandom = v; },
                    delegate { return selectedMod.thirdTextureGray; }, delegate (bool v) { selectedMod.thirdTextureGray = v; }));

            AddSection("Fourth texture (mask blue)", delegate { return showFourth; }, delegate (bool open) { showFourth = open; },
                delegate { return LayerSummary(selectedMod.fourthTextureName, selectedMod.fourthTextureColor); },
                LayerRows("Fourth Texture", terrain,
                    delegate { return selectedMod.fourthTextureName; }, delegate (string t) { selectedMod.fourthTextureName = t; },
                    delegate { return selectedMod.fourthTextureColor; }, delegate (Color c) { selectedMod.fourthTextureColor = c; },
                    delegate { return selectedMod.fourthTextureTiling; }, delegate (float v) { selectedMod.fourthTextureTiling = v; },
                    delegate { return selectedMod.fourthTextureTileRandom; }, delegate (bool v) { selectedMod.fourthTextureTileRandom = v; },
                    delegate { return selectedMod.fourthTextureGray; }, delegate (bool v) { selectedMod.fourthTextureGray = v; }));

            Separator();
            DialogGUIButton saveButton = new DialogGUIButton("Save", SaveStatic, 100f, itemHeight, false);
            saveButton.tooltipText = "Save the static (with its grass)";
            content.Add(new DialogGUIHorizontalLayout(saveButton, new DialogGUIFlexibleSpace(), new DialogGUIButton("Close", Close, 100f, itemHeight, false)));
        }


        /// <summary>
        /// The rows of the third / fourth texture (for its section): texture, color (alpha = strength), tiling, random (grass shader
        /// only: the terrain shader maps it like the terrain) and grayscale
        /// </summary>
        private DialogGUIBase[] LayerRows(string pickerTitle, bool terrain, Func<string> getTexture, Action<string> setTexture, Func<Color> getColor, Action<Color> setColor,
            Func<float> getTiling, Action<float> setTiling, Func<bool> getRandom, Action<bool> setRandom, Func<bool> getGray, Action<bool> setGray)
        {
            List<DialogGUIBase> row = new List<DialogGUIBase>
            {
                Label("Tiling:"),
                SmallFloatField(getTiling, setTiling),
                new DialogGUIFlexibleSpace()
            };
            if (!terrain)
            {
                row.Add(Label("Random:"));
                row.Add(KKControls.Switch(getRandom, delegate (bool v) { setRandom(v); selectedMod.ApplySettings(); }));
            }
            row.Add(Label("Gray:"));
            row.Add(KKControls.Switch(getGray, delegate (bool v) { setGray(v); selectedMod.ApplySettings(); }));
            return new DialogGUIBase[]
            {
                TextureRow("Texture:", pickerTitle, TextureUsage.Texture, getTexture, setTexture),
                ColorRow("Color:", getColor, setColor),
                new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft, row.ToArray())
            };
        }


        /// <summary>
        /// A folded layer: its texture, or "off" when it has none or its alpha is 0
        /// </summary>
        private static string LayerSummary(string texture, Color color)
        {
            if (string.IsNullOrEmpty(texture) || color.a <= 0f)
            {
                return "off";
            }
            return TexturePicker.ShortName(texture);
        }


        private DialogGUIBase SmallFloatField(Func<float> getValue, Action<float> setValue)
        {
            return TextField(delegate { return getValue().ToString(CultureInfo.InvariantCulture); },
                delegate (string s) { float value; if (TryParseFloat(s, out value)) { setValue(value); selectedMod.ApplySettings(); } },
                10, 60f);
        }


        private static DialogGUIButton IconOrTextButton(UIStyle style, string text, string tooltip, Callback action)
        {
            DialogGUIButton button = (style != null) ? KKStyle.IconButton(style, action, 32f, 32f) : new DialogGUIButton(text, action, 50f, itemHeight, false);
            button.tooltipText = tooltip;
            return button;
        }


        /// <summary>
        /// label ...... [texture name] : the button opens the texture picker
        /// </summary>
        private DialogGUIBase TextureRow(string label, string pickerTitle, TextureUsage usage, Func<string> getTexture, Action<string> setTexture)
        {
            return new DialogGUIHorizontalLayout(
                Label(label),
                new DialogGUIFlexibleSpace(),
                TextureButton(pickerTitle, usage, getTexture, setTexture, textureButtonWidth)
                );
        }


        private DialogGUIButton TextureButton(string pickerTitle, TextureUsage usage, Func<string> getTexture, Action<string> setTexture, float width)
        {
            DialogGUIButton button = new DialogGUIButton(
                delegate { return TexturePicker.ShortName(getTexture()); },
                delegate
                {
                    GrassColor2 mod = selectedMod;
                    TexturePicker.Open(pickerTitle, usage, getTexture, delegate (string texture) { if (mod == selectedMod) { setTexture(texture); selectedMod.ApplySettings(); } }, delegate { return isOpen && mod == selectedMod; });
                },
                delegate { return true; },
                width, itemHeight, false);
            button.tooltipText = "Choose the " + pickerTitle.ToLower();
            return button;
        }


        /// <summary>
        /// label ...... [r,g,b,a] [Edit] : Edit opens the color selector
        /// </summary>
        private DialogGUIBase ColorRow(string label, Func<Color> getColor, Action<Color> setColor, DialogGUIButton extraButton = null)
        {
            DialogGUIButton editButton = new DialogGUIButton("Edit", delegate
            {
                GrassColor2 mod = selectedMod;
                ColorSelector.callBack = delegate (Color c) { if (mod == selectedMod) { setColor(c); selectedMod.ApplySettings(); } };
                ColorSelector.selectedColor = getColor();
                ColorSelector.Open();
            }, 46f, itemHeight, false);
            editButton.tooltipText = "Pick the color";

            List<DialogGUIBase> row = new List<DialogGUIBase>
            {
                Label(label),
                new DialogGUIFlexibleSpace(),
                TextField(delegate { return ConfigNode.WriteColor(getColor()); }, delegate (string s) { Color c; if (TryParseColor(s, out c)) { setColor(c); selectedMod.ApplySettings(); } }, 40, extraButton != null ? colorFieldWidth - 64f : colorFieldWidth),
                editButton
            };
            if (extraButton != null)
            {
                row.Add(extraButton);
            }
            return new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft, row.ToArray());
        }


        private DialogGUIBase FloatRow(string label, Func<float> getValue, Action<float> setValue)
        {
            return TextRow(label,
                delegate { return getValue().ToString(CultureInfo.InvariantCulture); },
                delegate (string s) { float value; if (TryParseFloat(s, out value)) { setValue(value); selectedMod.ApplySettings(); } },
                10, numberWidth);
        }


        private DialogGUIBase TwoSwitchRow(string label1, Func<bool> get1, Action<bool> set1, string label2, Func<bool> get2, Action<bool> set2)
        {
            return new DialogGUIHorizontalLayout(
                Label(label1),
                KKControls.Switch(get1, set1),
                new DialogGUIFlexibleSpace(),
                Label(label2),
                KKControls.Switch(get2, set2)
                );
        }


        private static bool TryParseColor(string text, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string[] parts = text.Split(',');
            if (parts.Length < 3 || parts.Length > 4)
            {
                return false;
            }
            float[] values = new float[] { 1f, 1f, 1f, 1f };
            for (int i = 0; i < parts.Length; i++)
            {
                if (!TryParseFloat(parts[i], out values[i]))
                {
                    return false;
                }
            }
            color = new Color(values[0], values[1], values[2], values[3]);
            return true;
        }

        #endregion


        #region Actions

        private static void PickSurfaceColor()
        {
            KKTerrain terrain = selectedMod as KKTerrain;
            if (terrain != null)
            {
                // the terrain shader takes the terrain color itself
                terrain.SetOverwriteColor(false);
                return;
            }
            selectedMod.grassColor = GrassColorUtils.GetUnderGroundColor(selectedMod);
            selectedMod.ApplySettings();
        }


        /// <summary>
        /// The color field calls its setter whenever it loses the focus: only a real change sets the color (and so turns
        /// on overwrite_color)
        /// </summary>
        private static bool SameColor(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.002f && Mathf.Abs(a.g - b.g) < 0.002f && Mathf.Abs(a.b - b.b) < 0.002f && Mathf.Abs(a.a - b.a) < 0.002f;
        }


        /// <summary>
        /// The grass color as it is shown: the terrain color of a KKTerrain module that doesn't overwrite it
        /// </summary>
        private static Color ShownGrassColor(GrassColor2 mod)
        {
            KKTerrain terrain = mod as KKTerrain;
            if (terrain != null && !terrain.OverwriteColor)
            {
                Color c = terrain.terrainColor;
                return new Color(c.r, c.g, c.b, 1f);
            }
            return mod.grassColor;
        }


        private static void ReloadBlendMask()
        {
            KKGraphics.RemoveCache(selectedMod.blendMaskTextureName);
            selectedMod.ApplySettings();
        }


        /// <summary>
        /// Switches the selected grass mesh between KKTerrain (terrain shader) and GrassColor2. A component can't be
        /// replaced in place, so the instance is respawned: Despawn() saves every grass module's config, the selected
        /// mesh's node gets the new choice (KKTerrain.terrainShaderKey), and Spawn() attaches the chosen module.
        /// </summary>
        private void SwitchShader(bool terrainShader)
        {
            if (selectedMod == null || staticInstance == null || (selectedMod is KKTerrain) == terrainShader)
            {
                return;
            }
            string meshName = selectedMod.GrassMeshName;
            string materialOffset = selectedMod.MaterialOffset;
            TexturePicker.CloseWindow();

            staticInstance.Despawn();
            foreach (ConfigNode node in staticInstance.grassColor2Configs)
            {
                if (node.GetValue("GrassMeshName") == meshName && node.GetValue("MaterialOffset") == materialOffset)
                {
                    node.SetValue(KKTerrain.terrainShaderKey, terrainShader.ToString(), true);
                }
            }
            staticInstance.TrySpawn();

            GrassColor2[] mods = staticInstance.mesh.GetComponents<GrassColor2>();
            selectedMod = mods.FirstOrDefault(m => m.GrassMeshName == meshName && m.MaterialOffset == materialOffset);
            if (selectedMod == null && mods.Length > 0)
            {
                selectedMod = mods[0];
            }
            // like Open(): no highlight while the grass editor is open, it would hide the new shader's colors
            staticInstance.HighlightObject(Color.clear);
            // the new module is saved with the static; its old settings can't be undone
            InstanceEditor.MarkUnsaved(staticInstance);
            foreach (GrassColor2 mod in mods)
            {
                savedStates.Remember(mod);
            }
            ResetHistory();
            Reload();
        }


        private void SelectGrass(GrassColor2 grass)
        {
            selectedMod = grass;
            TexturePicker.CloseWindow();
            ResetHistory();
            // the rows differ between the terrain shader and GrassColor2, and the sections show the selected mesh
            Reload();
        }

        #endregion
    

        #region Undo / redo, unsaved changes

        /// <summary>
        /// The settings of a grass mesh that the editor changes (for undo / redo and the "unsaved" mark)
        /// </summary>
        private class GrassState
        {
            internal Color grassColor, tarmacColor, thirdColor, fourthColor;
            internal string overwriteColor, ownTextures;
            internal float ownSize, ownFarSize;
            internal string nearTexture, farTexture, tarmacTexture, blendMask, thirdTexture, fourthTexture;
            internal float nearTiling, farTiling, farDistance, thirdTiling, fourthTiling;
            internal Vector2 tarmacTiling;
            internal bool nearGray, farGray, tarmacGray, thirdGray, fourthGray, tarmacRandom, thirdRandom, fourthRandom;

            internal static GrassState Capture(GrassColor2 mod)
            {
                KKTerrain terrain = mod as KKTerrain;
                return new GrassState
                {
                    grassColor = mod.grassColor,
                    tarmacColor = mod.tarmacColor,
                    thirdColor = mod.thirdTextureColor,
                    fourthColor = mod.fourthTextureColor,
                    overwriteColor = (terrain != null) ? terrain.overwrite_color : null,
                    ownTextures = (terrain != null) ? terrain.own_textures : null,
                    ownSize = (terrain != null) ? terrain.own_texture_size : 1f,
                    ownFarSize = (terrain != null) ? terrain.own_texture_far_size : 1f,
                    nearTexture = mod.nearGrassTextureName,
                    farTexture = mod.farGrassTextureName,
                    tarmacTexture = mod.tarmacTextureName,
                    blendMask = mod.blendMaskTextureName,
                    thirdTexture = mod.thirdTextureName,
                    fourthTexture = mod.fourthTextureName,
                    nearTiling = mod.nearGrassTiling,
                    farTiling = mod.farGrassTiling,
                    farDistance = mod.farGrassBlendDistance,
                    thirdTiling = mod.thirdTextureTiling,
                    fourthTiling = mod.fourthTextureTiling,
                    tarmacTiling = mod.tarmacTiling,
                    nearGray = mod.nearGrassTextureGray,
                    farGray = mod.farGrassTextureGray,
                    tarmacGray = mod.tarmacTextureGray,
                    thirdGray = mod.thirdTextureGray,
                    fourthGray = mod.fourthTextureGray,
                    tarmacRandom = mod.tarmacTileRandom,
                    thirdRandom = mod.thirdTextureTileRandom,
                    fourthRandom = mod.fourthTextureTileRandom
                };
            }

            internal void Restore(GrassColor2 mod)
            {
                mod.grassColor = grassColor;
                mod.tarmacColor = tarmacColor;
                mod.thirdTextureColor = thirdColor;
                mod.fourthTextureColor = fourthColor;
                KKTerrain terrain = mod as KKTerrain;
                if (terrain != null && overwriteColor != null)
                {
                    terrain.overwrite_color = overwriteColor;
                }
                if (terrain != null && ownTextures != null)
                {
                    terrain.own_textures = ownTextures;
                    terrain.own_texture_size = ownSize;
                    terrain.own_texture_far_size = ownFarSize;
                }
                mod.nearGrassTextureName = nearTexture;
                mod.farGrassTextureName = farTexture;
                mod.tarmacTextureName = tarmacTexture;
                mod.blendMaskTextureName = blendMask;
                mod.thirdTextureName = thirdTexture;
                mod.fourthTextureName = fourthTexture;
                mod.nearGrassTiling = nearTiling;
                mod.farGrassTiling = farTiling;
                mod.farGrassBlendDistance = farDistance;
                mod.thirdTextureTiling = thirdTiling;
                mod.fourthTextureTiling = fourthTiling;
                mod.tarmacTiling = tarmacTiling;
                mod.nearGrassTextureGray = nearGray;
                mod.farGrassTextureGray = farGray;
                mod.tarmacTextureGray = tarmacGray;
                mod.thirdTextureGray = thirdGray;
                mod.fourthTextureGray = fourthGray;
                mod.tarmacTileRandom = tarmacRandom;
                mod.thirdTextureTileRandom = thirdRandom;
                mod.fourthTextureTileRandom = fourthRandom;
                mod.ApplySettings();
            }

            internal static bool Same(GrassState a, GrassState b)
            {
                return SameColor(a.grassColor, b.grassColor) && SameColor(a.tarmacColor, b.tarmacColor)
                    && SameColor(a.thirdColor, b.thirdColor) && SameColor(a.fourthColor, b.fourthColor)
                    && a.overwriteColor == b.overwriteColor && a.ownTextures == b.ownTextures && a.ownSize == b.ownSize && a.ownFarSize == b.ownFarSize
                    && a.nearTexture == b.nearTexture && a.farTexture == b.farTexture && a.tarmacTexture == b.tarmacTexture
                    && a.blendMask == b.blendMask && a.thirdTexture == b.thirdTexture && a.fourthTexture == b.fourthTexture
                    && a.nearTiling == b.nearTiling && a.farTiling == b.farTiling && a.farDistance == b.farDistance
                    && a.thirdTiling == b.thirdTiling && a.fourthTiling == b.fourthTiling && a.tarmacTiling == b.tarmacTiling
                    && a.nearGray == b.nearGray && a.farGray == b.farGray && a.tarmacGray == b.tarmacGray
                    && a.thirdGray == b.thirdGray && a.fourthGray == b.fourthGray
                    && a.tarmacRandom == b.tarmacRandom && a.thirdRandom == b.thirdRandom && a.fourthRandom == b.fourthRandom;
            }
        }


        private void ResetHistory()
        {
            if (selectedMod == null)
            {
                history = null;
                return;
            }
            GrassColor2 mod = selectedMod;
            history = new KKUndoHistory<GrassState>(
                delegate { return GrassState.Capture(mod); },
                delegate (GrassState state) { state.Restore(mod); },
                GrassState.Same);
            history.Reset();
        }


        private void Undo()
        {
            if (history != null && history.Undo())
            {
                MiscUtils.HUDMessage("Undo", 1, 2);
            }
        }


        private void Redo()
        {
            if (history != null && history.Redo())
            {
                MiscUtils.HUDMessage("Redo", 1, 2);
            }
        }


        /// <summary>
        /// Ctrl+Z / Ctrl+Y while the grass editor is open: undo / redo its changes (called by the instance editor's
        /// keys). Returns true when the keys were used.
        /// </summary>
        internal static bool HandleUndoKeys(bool undo, bool redo)
        {
            if (!isOpen)
            {
                return false;
            }
            if (undo)
            {
                instance.Undo();
            }
            if (redo)
            {
                instance.Redo();
            }
            return true;
        }


        private static void SaveStatic()
        {
            if (staticInstance == null)
            {
                return;
            }
            staticInstance.SaveConfig();
            InstanceEditor.MarkSaved(staticInstance);
            MiscUtils.HUDMessage("Saved changes to this object.", 10, 2);
        }


        /// <summary>
        /// True when a grass mesh of the static was changed since it was saved
        /// </summary>
        internal static bool HasUnsavedChanges(StaticInstance instance)
        {
            if (instance == null || instance.mesh == null)
            {
                return false;
            }
            foreach (GrassColor2 mod in instance.mesh.GetComponents<GrassColor2>())
            {
                if (savedStates.IsDirty(mod))
                {
                    return true;
                }
            }
            return false;
        }


        internal static void MarkSaved(StaticInstance instance)
        {
            if (instance == null || instance.mesh == null)
            {
                return;
            }
            foreach (GrassColor2 mod in instance.mesh.GetComponents<GrassColor2>())
            {
                savedStates.MarkSaved(mod);
            }
        }


        internal static void MarkAllSaved()
        {
            savedStates.MarkAllSaved();
        }

        #endregion
}
}
