using UnityEngine;
using CapsuleArena.Core.Networking.Models;

namespace CapsuleArena.UI.Networking
{
    public sealed class OnlineCreationEntryController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private OnlineRoomPanelController onlineRoomPanel;

        public void OpenOnline1v1()
        {
            if (onlineRoomPanel == null)
            {
                Debug.LogError("[OnlineCreationEntryController] onlineRoomPanel is NULL.");
                return;
            }

            onlineRoomPanel.Open(OnlineQueueMode.OneVsOne);
        }

        public void OpenOnline2v2()
        {
            if (onlineRoomPanel == null)
            {
                Debug.LogError("[OnlineCreationEntryController] onlineRoomPanel is NULL.");
                return;
            }

            onlineRoomPanel.Open(OnlineQueueMode.TwoVsTwo);
        }
    }
}
