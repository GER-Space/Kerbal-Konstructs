using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Undo / redo for an editor: the editor gives a snapshot of what it edits (capture), a way to put a snapshot
    /// back (restore) and a comparison (same). Poll() is called every frame and after changes: a new state keeps
    /// the state before it for Undo. Changes in quick succession (a held button or key, a gizmo drag) are one step.
    /// breaksHistory (optional): a change that can't be undone (e.g. another group) starts a new history.
    /// </summary>
    internal class KKUndoHistory<T>
    {
        private const float mergeTime = 0.5f;
        private const int maxSteps = 100;

        private readonly Func<T> capture;
        private readonly Action<T> restore;
        private readonly Func<T, T, bool> same;
        private readonly Func<T, T, bool> breaksHistory;

        private readonly List<T> undoStack = new List<T>();
        private readonly List<T> redoStack = new List<T>();
        private T lastState;
        private float lastChangeTime = 0f;
        private bool started = false;
        private bool restoring = false;

        internal KKUndoHistory(Func<T> capture, Action<T> restore, Func<T, T, bool> same, Func<T, T, bool> breaksHistory = null)
        {
            this.capture = capture;
            this.restore = restore;
            this.same = same;
            this.breaksHistory = breaksHistory;
        }

        internal bool CanUndo => undoStack.Count > 0;
        internal bool CanRedo => redoStack.Count > 0;

        /// <summary>Starts a new history at the current state (a new selection)</summary>
        internal void Reset()
        {
            undoStack.Clear();
            redoStack.Clear();
            lastState = capture();
            lastChangeTime = 0f;
            started = true;
        }

        /// <summary>Stops recording (the editor was closed)</summary>
        internal void Stop()
        {
            undoStack.Clear();
            redoStack.Clear();
            started = false;
        }

        internal void Poll()
        {
            if (!started || restoring)
            {
                return;
            }
            T current = capture();
            if (same(current, lastState))
            {
                return;
            }
            if (breaksHistory != null && breaksHistory(lastState, current))
            {
                Reset();
                return;
            }
            float now = Time.unscaledTime;
            if (undoStack.Count == 0 || now - lastChangeTime > mergeTime)
            {
                undoStack.Add(lastState);
                if (undoStack.Count > maxSteps)
                {
                    undoStack.RemoveAt(0);
                }
            }
            redoStack.Clear();
            lastState = current;
            lastChangeTime = now;
        }

        internal bool Undo()
        {
            return Move(undoStack, redoStack);
        }

        internal bool Redo()
        {
            return Move(redoStack, undoStack);
        }

        private bool Move(List<T> from, List<T> to)
        {
            Poll();
            if (!started || from.Count == 0)
            {
                return false;
            }
            T state = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(capture());
            restoring = true;
            try
            {
                restore(state);
            }
            finally
            {
                restoring = false;
            }
            lastState = capture();
            // the next change is a step of its own
            lastChangeTime = 0f;
            return true;
        }
    }


    /// <summary>
    /// Remembers the saved state of the objects an editor changed, for the "unsaved" marks and the question when
    /// leaving the editor: Remember() when an object is first edited (its state then counts as saved), MarkSaved()
    /// after saving it, MarkAllSaved() after "Save all". Kept for the session, also while the editor is closed.
    /// </summary>
    internal class KKSavedStates<TKey, TState>
    {
        private readonly Dictionary<TKey, TState> saved = new Dictionary<TKey, TState>();
        private readonly Func<TKey, TState> capture;
        private readonly Func<TState, TState, bool> same;
        private readonly Func<TKey, bool> isAlive;

        internal KKSavedStates(Func<TKey, TState> capture, Func<TState, TState, bool> same, Func<TKey, bool> isAlive)
        {
            this.capture = capture;
            this.same = same;
            this.isAlive = isAlive;
        }

        internal void Remember(TKey key)
        {
            if (key != null && !saved.ContainsKey(key) && isAlive(key))
            {
                saved[key] = capture(key);
            }
        }

        internal void MarkSaved(TKey key)
        {
            if (key != null && isAlive(key))
            {
                saved[key] = capture(key);
            }
        }

        internal void MarkAllSaved()
        {
            foreach (TKey key in saved.Keys.ToList())
            {
                if (isAlive(key))
                {
                    saved[key] = capture(key);
                }
                else
                {
                    saved.Remove(key);
                }
            }
        }

        internal bool TryGetSaved(TKey key, out TState state)
        {
            if (key == null)
            {
                state = default(TState);
                return false;
            }
            return saved.TryGetValue(key, out state);
        }


        internal void Forget(TKey key)
        {
            if (key != null)
            {
                saved.Remove(key);
            }
        }

        internal bool IsDirty(TKey key)
        {
            TState state;
            return key != null && saved.TryGetValue(key, out state) && isAlive(key) && !same(capture(key), state);
        }

        internal int DirtyCount
        {
            get
            {
                return saved.Keys.Count(IsDirty);
            }
        }
    }
}
