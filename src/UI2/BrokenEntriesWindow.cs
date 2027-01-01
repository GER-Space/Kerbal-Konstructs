using KerbalKonstructs.Core;
using KerbalKonstructs.Modules.Career;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Debug mode, in the Space Center scene (from the KSCManager): how many entries of the save game KK can't use, which
    /// ones, and a button that deletes them (BrokenSaveEntries)
    /// </summary>
    internal static class BrokenEntriesWindow
    {
        private const float windowWidth = 320f;

        private static readonly KKWindowFrame frame = new KKWindowFrame(new WindowSpec
        {
            Name = "KKBrokenEntries",
            Title = "Broken Save Entries",
            Width = windowWidth,
            ControlLock = "KK_BrokenEntries",
        }, CreateContent);


        internal static void Open()
        {
            frame.Open();
        }


        private static void CreateContent(List<DialogGUIBase> content)
        {
            int count = BrokenSaveEntries.Count;
            if (count == 0)
            {
                content.Add(new DialogGUILabel("This save game has no broken entries.", KKStyle.whiteLabel));
            }
            else
            {
                content.Add(new DialogGUILabel("Broken entries in this save game: " + count + ". Their mod or model is missing, or they have an error. KK keeps them, so they work again when the mod is back.", KKStyle.whiteLabel));
                content.Add(EntryList());
            }

            DialogGUIButton deleteButton = new DialogGUIButton("Delete All", ConfirmDelete, delegate { return BrokenSaveEntries.Count > 0; }, 140.0f, 30.0f, false);
            deleteButton.tooltipText = "Deletes all broken entries from the save game";
            content.Add(new DialogGUIHorizontalLayout(
                deleteButton,
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("Close", delegate { frame.Close(); }, 140.0f, 30.0f, false)));
        }


        private static DialogGUIScrollList EntryList()
        {
            List<DialogGUIBase> list = new List<DialogGUIBase>();
            list.Add(new DialogGUIContentSizer(ContentSizeFitter.FitMode.Unconstrained, ContentSizeFitter.FitMode.PreferredSize, true));
            foreach (BrokenSaveEntries.Kind kind in BrokenSaveEntries.GetAll())
            {
                if (kind.names.Length == 0)
                {
                    continue;
                }
                list.Add(new DialogGUILabel(kind.title + ": " + kind.names.Length, KKStyle.goldLabel, true, false));
                foreach (string line in BrokenSaveEntries.Summary(kind))
                {
                    list.Add(new DialogGUILabel("   " + line, KKStyle.whiteLabel, true, false));
                }
            }
            var layout = new DialogGUIVerticalLayout(10, 100, 2, new RectOffset(4, 20, 4, 4), TextAnchor.UpperLeft, list.ToArray());
            return new DialogGUIScrollList(new Vector2(windowWidth - 20f, 200f), false, true, layout);
        }


        private static void ConfirmDelete()
        {
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KKConfirmDeleteBroken",
                    "Delete all broken entries (" + BrokenSaveEntries.Count + ") from this save game? They don't come back when their mod is installed again, and vessels and resources stored in them are lost.",
                    "Delete broken entries", HighLogic.UISkin,
                    new DialogGUIButton("Delete", Delete, true),
                    new DialogGUIButton("Cancel", delegate { }, true)),
                false, HighLogic.UISkin);
        }


        private static void Delete()
        {
            int count = BrokenSaveEntries.Count;
            BrokenSaveEntries.DeleteAll();
            MiscUtils.HUDMessage("Broken entries deleted: " + count + ". They are gone from the save game with its next save", 10, 2);
            frame.ReloadLater();
            KSCManager.ReloadLater();
        }
    }
}
