using System;
using System.Collections.Generic;
using UnityEngine;

namespace Portfolio.Core.Events
{
    /// <summary>
    /// Generic base for typed event channels. Concrete channel types (GameEventInt, GameEventBool,
    /// GameEventFloat) each live in a file named after the class: Unity player builds can only bind a
    /// ScriptableObject asset to its script when the file name matches the class name.
    /// </summary>
    public abstract class GameEvent<T> : ScriptableObject
    {
        private readonly List<Action<T>> _listeners = new List<Action<T>>(8);

        public void Register(Action<T> listener)
        {
            if (listener != null && !_listeners.Contains(listener))
            {
                _listeners.Add(listener);
            }
        }

        public void Unregister(Action<T> listener)
        {
            _listeners.Remove(listener);
        }

        public void Raise(T value)
        {
            for (int i = _listeners.Count - 1; i >= 0; i--)
            {
                _listeners[i]?.Invoke(value);
            }
        }
    }
}
