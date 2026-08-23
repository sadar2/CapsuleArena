using UnityEngine;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.UI.Networking;

namespace CapsuleArena.UI.Networking
{
    public sealed class OnlineCreationEntryController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MatchCreationController matchCreation;
        [SerializeField] private OnlineRoomPanelController onlineRoomPanel;

        private void Awake()
        {
            if (matchCreation == null)
                matchCreation = GetComponentInParent<MatchCreationController>(true);

            if (matchCreation == null)
                matchCreation = FindFirstObjectByType<MatchCreationController>(FindObjectsInactive.Include);

            if (onlineRoomPanel == null)
                onlineRoomPanel = FindFirstObjectByType<OnlineRoomPanelController>(FindObjectsInactive.Include);
        }

        public void OpenOnline1v1()
        {
            if (matchCreation != null)
            {
                matchCreation.OpenOnlineFromEntry(OnlineQueueMode.OneVsOne);
                return;
            }

            OpenOnlineFallback(OnlineQueueMode.OneVsOne);
        }

        public void OpenOnline2v2()
        {
            if (matchCreation != null)
            {
                matchCreation.OpenOnlineFromEntry(OnlineQueueMode.TwoVsTwo);
                return;
            }

            OpenOnlineFallback(OnlineQueueMode.TwoVsTwo);
        }

        private void OpenOnlineFallback(OnlineQueueMode mode)
        {
            if (onlineRoomPanel == null)
            {
                Debug.LogError("[OnlineCreationEntryController] onlineRoomPanel is NULL.");
                return;
            }

            onlineRoomPanel.Open(mode);
        }
    }
}
