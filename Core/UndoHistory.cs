using System;
using System.Collections.Generic;

namespace TrophyPrompt.Core
{
    // Bounded undo/redo of whole-state snapshots. Record() is called with the
    // state just before an edit; Undo/Redo swap the current state for the
    // stored one, so every step can be undone and redone again.
    public sealed class UndoHistory<T> where T : class
    {
        private readonly LinkedList<T> _undo = new LinkedList<T>();
        private readonly Stack<T> _redo = new Stack<T>();
        private readonly int _capacity;

        public UndoHistory(int capacity = 50)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _capacity = capacity;
        }

        public bool CanUndo => _undo.Count > 0;

        public bool CanRedo => _redo.Count > 0;

        public int UndoCount => _undo.Count;

        public void Record(T before)
        {
            if (before == null)
            {
                throw new ArgumentNullException(nameof(before));
            }
            _undo.AddLast(before);
            if (_undo.Count > _capacity)
            {
                _undo.RemoveFirst();
            }
            // A new edit makes the redone future unreachable.
            _redo.Clear();
        }

        // Drops the last Record() when the edit it guarded did not happen.
        public void DiscardLast()
        {
            if (_undo.Count > 0)
            {
                _undo.RemoveLast();
            }
        }

        public bool TryUndo(T current, out T restore)
        {
            if (_undo.Count == 0 || current == null)
            {
                restore = null;
                return false;
            }
            restore = _undo.Last.Value;
            _undo.RemoveLast();
            _redo.Push(current);
            return true;
        }

        public bool TryRedo(T current, out T restore)
        {
            if (_redo.Count == 0 || current == null)
            {
                restore = null;
                return false;
            }
            restore = _redo.Pop();
            _undo.AddLast(current);
            if (_undo.Count > _capacity)
            {
                _undo.RemoveFirst();
            }
            return true;
        }

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
        }
    }
}
