using KerbalKonstructs.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Chooses the KSC building a static stands in for in the Space Center scene (its KSCRole, see SpaceCenterRole)
    /// </summary>
    internal class SpaceCenterRoleSelector : KKEditorWindow
    {
        private static SpaceCenterRoleSelector _instance = null;
        private static SpaceCenterRoleSelector instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new SpaceCenterRoleSelector();
                }
                return _instance;
            }
        }

        internal static StaticInstance staticInstance;

        protected override string WindowName => "SpaceCenterRoleSelector";
        protected override string WindowTitle => "KSC Building";
        protected override float WindowWidth => 280f;
        protected override Vector2 DefaultPosition => new Vector2(0.6f, 0.5f);


        /// <summary>
        /// The static's role as shown on the instance editor's button
        /// </summary>
        internal static string RoleText(StaticInstance instance)
        {
            if (instance == null)
            {
                return "";
            }
            SpaceCenterRole.Role role = SpaceCenterRole.Of(instance);
            if (role == null)
            {
                return SpaceCenterRole.None;
            }
            if (string.IsNullOrEmpty(instance.KSCRole))
            {
                SpaceCenterRole.AutomaticRole(instance, out string source);
                return role.title + " (" + source + ")";
            }
            return role.title;
        }


        internal static void Open()
        {
            if (staticInstance == null)
            {
                return;
            }
            instance.DismissDialog();
            instance.Build();
        }


        internal static void CloseWindow()
        {
            if (_instance != null)
            {
                _instance.DismissDialog();
            }
            staticInstance = null;
        }


        public override void Close()
        {
            DismissDialog();
            staticInstance = null;
        }


        protected override void OnUpdate()
        {
            // close with the Instance editor, or when another static is selected there
            if (staticInstance == null || !InstanceEditor.instance.IsOpen() || InstanceEditor.selectedInstance != staticInstance)
            {
                Close();
            }
        }


        protected override void CreateContent()
        {
            content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), GoldLabel(delegate { return (staticInstance == null) ? "" : staticInstance.model.title; }), new DialogGUIFlexibleSpace()));

            List<DialogGUIBase> list = new List<DialogGUIBase>();
            list.Add(new DialogGUIContentSizer(ContentSizeFitter.FitMode.Unconstrained, ContentSizeFitter.FitMode.PreferredSize, true));
            list.Add(RoleButton(SpaceCenterRole.None, SpaceCenterRole.None, "Not a KSC building"));
            string source = "";
            string automatic = staticInstance != null ? SpaceCenterRole.AutomaticRole(staticInstance, out source) : null;
            if (automatic != null)
            {
                list.Add(RoleButton(null, "Automatic: " + SpaceCenterRole.Get(automatic).title + " (" + source + ")", "The role from the static's " + source));
            }
            foreach (SpaceCenterRole.Role role in SpaceCenterRole.roles)
            {
                list.Add(RoleButton(role.name, role.title, role.IsLaunchSite ? "Clicking the static in the Space Center launches from its launch site" : "Clicking the static in the Space Center enters the " + role.title));
            }
            var layout = new DialogGUIVerticalLayout(10, 100, 4, new RectOffset(4, 20, 4, 4), TextAnchor.UpperLeft, list.ToArray());
            content.Add(new DialogGUIScrollList(new Vector2(WindowWidth - 20f, Mathf.Min(320f, 30f * (list.Count - 1) + 10f)), false, true, layout));
            content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), Label("Save the static to keep the role"), new DialogGUIFlexibleSpace()));
        }


        private DialogGUIButton RoleButton(string value, string title, string tooltip)
        {
            DialogGUIButton button = new DialogGUIButton(title, delegate { SetRole(value); },
                delegate { return staticInstance != null && staticInstance.KSCRole != value; }, 230f, itemHeight, false);
            button.tooltipText = tooltip;
            return button;
        }


        internal static void SetRole(string value)
        {
            if (staticInstance == null)
            {
                return;
            }
            staticInstance.KSCRole = value;
            SpaceCenterRole.Apply(staticInstance);
        }
    }
}
