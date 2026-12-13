using LumenBridge.Sleepwalker;
using UnityEngine;

namespace LumenBridge.Level
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class KillLine : MonoBehaviour
    {
        private void Awake()
        {
            Collider2D col = GetComponent<Collider2D>();
            col.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.TryGetComponent(out SleepwalkerMotor motor))
            {
                motor.ForceWakeUp();
            }
        }
    }
}
