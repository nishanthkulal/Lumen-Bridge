using LumenBridge.Level;
using Portfolio.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LumenBridge.UI
{
    public sealed class TitleScreenController : MonoBehaviour
    {
        [SerializeField] private Button startButton;

        private void Start()
        {
            if (startButton != null)
            {
                startButton.onClick.AddListener(OnStartClicked);
            }
        }

        public void Configure(Button btn)
        {
            startButton = btn;
        }

        private static void OnStartClicked()
        {
            GameStateMachine gsm = ServiceLocator.Get<GameStateMachine>();
            gsm?.GoToLevelMap();
        }
    }
}
