using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using KSPAssets.KSPedia;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.UIKit
{
    /// <summary>A page drawn as KSP UI, 1024 × 768 like the prefabs of KSP's own slides</summary>
    internal class PediaScreen : PediaCanvas
    {
        private readonly RectTransform root;

        private PediaScreen(string name)
        {
            root = Kit.NewRect(name, null);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 1f);
            // KSPedia scales a slide by this size
            root.sizeDelta = new Vector2(Width, Height);
        }

        public static GameObject Create(PediaPage page)
        {
            PediaScreen screen = new PediaScreen(page.name);
            page.draw(screen);
            return screen.root.gameObject;
        }

        private RectTransform Place(string name, float x, float y, float w, float h)
        {
            RectTransform rect = Kit.NewRect(name, root);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public override void Box(float x, float y, float w, float h, string color)
        {
            Image image = Place("Box", x, y, w, h).gameObject.AddComponent<Image>();
            image.color = Kit.Hex(color);
            image.raycastTarget = false;
        }

        public override void Text(float x, float y, float w, float h, string text, float size, string color, Align align = Align.Left, bool bold = false, bool middle = false)
        {
            RectTransform rect = Place("Text", x, y, w, h);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            // TextMeshPro gives a new text its default size (200 × 50), whatever the RectTransform had before
            rect.sizeDelta = new Vector2(w, h);
            label.font = Kit.Font;
            label.color = Kit.Hex(color);
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.richText = true;
            label.enableWordWrapping = true;
            label.lineSpacing = 0f;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size * 0.75f;
            label.alignment = align == Align.Right ? (middle ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.TopRight)
                : align == Align.Center ? (middle ? TextAlignmentOptions.Midline : TextAlignmentOptions.Top)
                : (middle ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.TopLeft);
            label.raycastTarget = false;
            label.text = text;
        }

        public override void Picture(float x, float y, float w, float h, string texture)
        {
            Show(x, y, w, h, GameDatabase.Instance.GetTexture(texture, false));
        }

        public override void Model(float x, float y, float w, float h, string model)
        {
            Texture picture = null;
            try
            {
                picture = API.GetModelPreview(model, 256);
            }
            catch (Exception e)
            {
                Core.Log.UserWarning("KSPedia: no preview of " + model + ": " + e.Message);
            }
            Show(x, y, w, h, picture);
        }

        private void Show(float x, float y, float w, float h, Texture texture)
        {
            Kit.Picture(Place("Picture", x, y, w, h), texture, w, h).rectTransform.Fill();
        }

        public override void Arrow(float x0, float y0, float x1, float y1, string color)
        {
            Vector2 from = new Vector2(x0, y0), to = new Vector2(x1, y1), d = (to - from).normalized;
            Line(from, to, color);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 back = new Vector2(-d.x * 0.8f - side * d.y * 0.6f, -d.y * 0.8f + side * d.x * 0.6f);
                Line(to, to + back * 11f, color);
            }
        }

        private void Line(Vector2 from, Vector2 to, string color)
        {
            Vector2 d = to - from;
            RectTransform rect = Place("Line", from.x, from.y, d.magnitude, 2.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(from.x, -from.y);
            rect.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = Kit.Hex(color);
            image.raycastTarget = false;
        }
    }


    internal static class RectExtensions
    {
        /// <summary>As large as its parent</summary>
        internal static void Fill(this RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }


    /// <summary>
    /// The mods' chapters in KSP's KSPedia (API.AddKSPediaChapter). Stock pages are prefabs in asset bundles made with
    /// Unity's part tools; these are drawn when they're opened (PediaScreen), so they can show what is loaded. The
    /// chapters go into KSPedia's database before its table of contents is made, and their screens are drawn where
    /// KSPedia would load a bundle.
    /// </summary>
    internal static class PediaChapters
    {
        private class Chapter
        {
            internal string title;
            internal Func<IEnumerable<PediaPage>> pages;
            internal List<PediaPage> built = new List<PediaPage>();
        }

        private static readonly List<Chapter> chapters = new List<Chapter>();


        /// <summary>A chapter at the end of the contents; added again under the same title it replaces the old one</summary>
        internal static void Add(string title, Func<IEnumerable<PediaPage>> pages)
        {
            chapters.RemoveAll(c => c.title == title);
            chapters.Add(new Chapter { title = title, pages = pages });
        }


        /// <summary>The chapters into KSPedia's database (each on its own: one that fails doesn't stop the others)</summary>
        internal static void Register(KSPediaDatabase db)
        {
            foreach (Chapter chapter in chapters)
            {
                try
                {
                    chapter.built = (chapter.pages() ?? new PediaPage[0]).Where(p => p != null && !string.IsNullOrEmpty(p.name)).ToList();
                    if (chapter.built.Count == 0)
                    {
                        continue;
                    }
                    KSPediaDatabase.Category category = db.GetCategory(chapter.title, null) ?? db.AddCategory(chapter.title, null);
                    category.title = chapter.title;
                    // the first page belongs to the chapter itself
                    category.titleScreen = chapter.built[0].name;
                    category.screens.Clear();
                    foreach (PediaPage page in chapter.built)
                    {
                        if (db.GetScreen(page.name) == null)
                        {
                            db.screens.Add(new KSPediaDatabase.Screen { name = page.name, title = page.title });
                        }
                        if (page != chapter.built[0])
                        {
                            category.screens.Add(page.name);
                        }
                    }
                }
                catch (Exception e)
                {
                    // KSPedia works on without this chapter
                    chapter.built = new List<PediaPage>();
                    Core.Log.UserWarning("KSPedia: could not add the chapter " + chapter.title + ": " + e);
                }
            }
        }


        internal static PediaPage Find(string name)
        {
            foreach (Chapter chapter in chapters)
            {
                foreach (PediaPage page in chapter.built)
                {
                    if (page.name == name)
                    {
                        return page;
                    }
                }
            }
            return null;
        }


        [HarmonyPatch(typeof(KSPAssets.KSPedia.KSPedia), "OnDatabaseReady")]
        private static class DatabaseReady
        {
            private static void Prefix(KSPediaDatabase ___db)
            {
                try
                {
                    Register(___db);
                }
                catch (Exception e)
                {
                    Core.Log.UserWarning("KSPedia: could not add the mods' chapters: " + e);
                }
            }
        }


        [HarmonyPatch(typeof(KSPediaController), "ShowScreen")]
        private static class ShowScreen
        {
            private static readonly MethodInfo onInstantiate = AccessTools.Method(typeof(KSPediaController), "OnInstantiateScreenPrefab");
            private static readonly MethodInfo onShow = AccessTools.Method(typeof(KSPediaController), "OnShowScreen");

            private static bool Prefix(KSPediaController __instance, string name, ref bool __result, KSPediaDatabase ___db,
                Dictionary<string, GameObject> ___loadedSlides, ref string ___currentActiveSlideName)
            {
                PediaPage page = Find(name);
                KSPediaDatabase.Screen screen = page != null ? ___db.GetScreen(name) : null;
                if (screen == null)
                {
                    return true;
                }
                try
                {
                    // drawn anew each time: the numbers and the pictures as they are now
                    GameObject content = PediaScreen.Create(page);
                    if (!string.IsNullOrEmpty(___currentActiveSlideName) && ___loadedSlides.TryGetValue(___currentActiveSlideName, out GameObject current) && current != null)
                    {
                        current.SetActive(false);
                    }
                    if (___loadedSlides.TryGetValue(name, out GameObject old))
                    {
                        ___loadedSlides.Remove(name);
                        UnityEngine.Object.Destroy(old);
                    }
                    ___loadedSlides.Add(name, content);
                    ___currentActiveSlideName = name;
                    // as after loading a bundle: scaled into the window, then title and buttons
                    onInstantiate.Invoke(__instance, new object[] { content });
                    onShow.Invoke(__instance, new object[] { screen });
                    __result = true;
                }
                catch (Exception e)
                {
                    Core.Log.UserWarning("KSPedia: could not show " + name + ": " + e);
                    __result = false;
                }
                return false;
            }

            /// <summary>
            /// Back from a mod's page to a stock one that is loaded already: KSPedia only switches it on, so the window's
            /// title and buttons would stay the mod page's
            /// </summary>
            private static void Postfix(KSPediaController __instance, string name, KSPediaDatabase ___db, Dictionary<string, GameObject> ___loadedSlides, string ___currentActiveSlideName)
            {
                if (Find(name) == null && ___currentActiveSlideName == name && ___loadedSlides.ContainsKey(name) && ___db.GetScreen(name) is KSPediaDatabase.Screen screen)
                {
                    onShow.Invoke(__instance, new object[] { screen });
                }
            }
        }
    }
}
