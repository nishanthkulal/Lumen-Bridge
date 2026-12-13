using System;
using System.Collections.Generic;
using UnityEngine;

namespace Portfolio.Core.Events
{
    /// <summary>
    /// Zero-allocation ScriptableObject event channel for parameterless events.
    /// </summary>
    [CreateAssetMenu(menuName = "LumenBridge/Events/Game Event", fileName = "Ev_New")]
    public class GameEvent : ScriptableObject
    {
        private readonly List<Action> _listeners = new List<Action>(8);

        public void Register(Action listener)
        {
            if (listener != null && !_listeners.Contains(listener))
            {
                _listeners.Add(listener);
            }
        }

        public void Unregister(Action listener)
        {
            _listeners.Remove(listener);
        }

        public void Raise()
        {
            for (int i = _listeners.Count - 1; i >= 0; i--)
            {
                _listeners[i]?.Invoke();
            }
        }
    }
}
