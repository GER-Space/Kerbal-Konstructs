namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// While the player types into a text field of a KK window, KSP's keyboard shortcuts (staging, map, camera, action
    /// groups, ...) are locked, so the key presses only go to the text field. KK's own editor keys already check
    /// KKEditorWindow.IsTyping().
    /// </summary>
    internal static class TextInputLock
    {
        private const string lockName = "KK_TextInput";
        private static bool locked = false;

        /// <summary>
        /// Called every frame (KerbalKonstructs.Update)
        /// </summary>
        internal static void Update()
        {
            bool typing = KKEditorWindow.IsTyping();
            if (typing && !locked)
            {
                InputLockManager.SetControlLock(ControlTypes.KEYBOARDINPUT, lockName);
                locked = true;
            }
            else if (!typing && locked)
            {
                Release();
            }
        }

        /// <summary>
        /// Removes the lock (also when the scene changes, as locks survive scene changes)
        /// </summary>
        internal static void Release()
        {
            InputLockManager.RemoveControlLock(lockName);
            locked = false;
        }
    }
}
