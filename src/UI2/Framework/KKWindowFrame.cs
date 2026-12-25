using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// What a KK window is: its name (for the saved position), title, size, default position and behaviour
    /// </summary>
    internal class WindowSpec
    {
        /// <summary>Name of the window: its saved position and KSP's dialog name. Unique per window.</summary>
        internal string Name;
        /// <summary>Text in the "-KK-  title  X" bar</summary>
        internal string Title = "";
        /// <summary>The mod's mark at the left of the title bar</summary>
        internal string Brand = "-KK-";
        /// <summary>A title that changes while the window is open (instead of Title)</summary>
        internal Func<string> TitleText = null;
        internal float Width = 340f;
        /// <summary>Minimum height: the window grows with its content</summary>
        internal float MinHeight = 50f;
        /// <summary>Where the window opens when no position was saved: its center as a fraction of the screen</summary>
        internal Vector2 DefaultPosition = new Vector2(0.5f, 0.5f);
        /// <summary>Show the "-KK-  title  X" bar</summary>
        internal bool TitleBar = true;
        internal bool Modal = false;
        /// <summary>A control lock (InputLockManager) held while the window is open; null: none</summary>
        internal string ControlLock = null;
    }


    /// <summary>
    /// A KK window: everything that is the same for all of them, so a window only adds its rows.
    /// - spawns the dialog (KSP's PopupDialog, for now) at the saved or default position, with the "-KK-  title  X"
    ///   bar, dragging up to the screen border and the position kept on screen (KKWindowDrag, KKWindowPlacement),
    ///   KK's icon buttons, controls and tooltips
    /// - saves the position when it closes or is rebuilt (WindowManager2)
    /// - calls onUpdate every frame while it is open; an exception there is logged once and closes the window
    /// - holds a control lock while it is open, if the spec names one; also released when KSP closes the dialog itself
    ///   (a button with dismissOnSelect)
    /// Usage:
    ///   frame = new KKWindowFrame(new WindowSpec { Name = "MyWindow", Title = "My Window" }, content => { content.Add(...); });
    ///   frame.Open();  frame.Reload();  frame.Close();
    /// </summary>
    internal sealed class KKWindowFrame
    {
        private readonly WindowSpec spec;
        private readonly Action<List<DialogGUIBase>> createContent;

        /// <summary>Called every frame while the window is open</summary>
        internal Action OnUpdate = null;
        /// <summary>What the red X does; null: Close()</summary>
        internal Action OnCloseButton = null;
        /// <summary>Called after the window was closed (not on Reload)</summary>
        internal Action OnClosed = null;
        /// <summary>Called after the window was built (opened or reloaded): for UI added to KSP's controls</summary>
        internal Action OnBuilt = null;
        /// <summary>What happens when onUpdate throws (after the exception was logged); null: Close()</summary>
        internal Action OnUpdateFailed = null;

        private List<DialogGUIBase> content;
        private bool reloadPending = false;

        internal PopupDialog Dialog { get; private set; }

        internal bool IsOpen => Dialog != null;

        internal WindowSpec Spec => spec;


        internal KKWindowFrame(WindowSpec spec, Action<List<DialogGUIBase>> createContent)
        {
            if (spec == null || string.IsNullOrEmpty(spec.Name))
            {
                throw new ArgumentException("A KK window needs a spec with a name");
            }
            this.spec = spec;
            this.createContent = createContent;
        }


        internal void Open()
        {
            if (IsOpen)
            {
                return;
            }
            Build();
            if (!string.IsNullOrEmpty(spec.ControlLock))
            {
                InputLockManager.SetControlLock(spec.ControlLock);
            }
        }


        internal void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            Dismiss();
            if (!string.IsNullOrEmpty(spec.ControlLock))
            {
                InputLockManager.RemoveControlLock(spec.ControlLock);
            }
            OnClosed?.Invoke();
        }


        internal void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }


        /// <summary>
        /// Builds the window again (e.g. when rows appear or disappear), at the same place
        /// </summary>
        internal void Reload()
        {
            if (!IsOpen)
            {
                return;
            }
            Dismiss();
            Build();
        }


        /// <summary>
        /// Reload at the next update: for a button that changes the rows, as the window can't be rebuilt while it
        /// handles the click
        /// </summary>
        internal void ReloadLater()
        {
            reloadPending = true;
        }


        private void Build()
        {
            KKStyle.Init();
            reloadPending = false;
            content = new List<DialogGUIBase>();
            if (spec.TitleBar)
            {
                content.Add(TitleBar());
            }
            createContent?.Invoke(content);

            Rect windowRect = new Rect(WindowManager2.GetPosition(spec.Name, spec.DefaultPosition), new Vector2(spec.Width, spec.MinHeight));
            MultiOptionDialog optionDialog = new MultiOptionDialog(spec.Name, null, TitleNow(), null, windowRect, content.ToArray());
            Dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), optionDialog, false, null, spec.Modal);
            // dragging up to the screen border, kept on screen at its saved position
            KKWindowDrag.Attach(Dialog);
            // KSP's own title: the KK title bar is in the content
            GameObject title = Dialog.gameObject.GetChild("Title");
            if (title != null)
            {
                title.SetActive(false);
            }
            Dialog.dialogToDisplay.OnUpdate += SafeUpdate;
            PopupDialog spawned = Dialog;
            Dialog.onDestroy.AddListener(delegate { OnDialogDestroyed(spawned); });
            KKStyle.ApplyIconButtons(content);
            KKControls.ApplyControls(content);
            KKStyle.AttachTooltips(content);
            OnBuilt?.Invoke();
        }


        private string TitleNow()
        {
            return spec.TitleText != null ? spec.TitleText() : spec.Title;
        }


        private void Dismiss()
        {
            if (Dialog != null)
            {
                WindowManager2.SavePosition(Dialog);
                Dialog.Dismiss();
            }
            Dialog = null;
        }


        /// <summary>
        /// KSP closed the window itself (a button with dismissOnSelect, a scene change): it is closed.
        /// Unity calls this at the end of the frame the dialog was destroyed in; a dialog the frame dismissed itself
        /// (Close: Dialog is null, Reload: Dialog is the new one) is not the current one any more.
        /// </summary>
        private void OnDialogDestroyed(PopupDialog destroyed)
        {
            if (!ReferenceEquals(destroyed, Dialog))
            {
                return;
            }
            Dialog = null;
            if (!string.IsNullOrEmpty(spec.ControlLock))
            {
                InputLockManager.RemoveControlLock(spec.ControlLock);
            }
            OnClosed?.Invoke();
        }


        private void SafeUpdate()
        {
            if (Dialog == null)
            {
                return;
            }
            try
            {
                if (reloadPending)
                {
                    Reload();
                    return;
                }
                OnUpdate?.Invoke();
            }
            catch (Exception e)
            {
                Log.UserError(spec.Name + ": " + e);
                if (OnUpdateFailed != null)
                {
                    OnUpdateFailed();
                }
                else
                {
                    Close();
                }
            }
        }


        private DialogGUIBase TitleBar()
        {
            return new DialogGUIHorizontalLayout(
                new DialogGUILabel(spec.Brand, KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUILabel(delegate { return TitleNow(); }, KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("X", delegate { if (OnCloseButton != null) { OnCloseButton(); } else { Close(); } }, 21f, 21.0f, false, KKStyle.DeadButtonRed)
                );
        }
    }
}
