using System.Collections.Generic;
using System.Text;
using CapsuleArena.Core.Auth;
using CapsuleArena.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapsuleArena.UI.Menus.Rankings
{
    /// <summary>
    /// Overlay de rankings en Scene_MainMenu (Fase 9.2).
    ///
    /// Vive en UIController (activo). PanelRankings queda desactivado por defecto.
    /// Busca objetos por nombre si el Inspector está vacío:
    ///   PanelRankings, RankingsButton, TabInternationalImage, TabRegionalImage,
    ///   ReturnButton, ListArenaText, StatusText, ErrorText.
    ///
    /// No toca las cabeceras (PositionColumText, NameColumText, etc.).
    /// </summary>
    public sealed class RankingsPanelController : MonoBehaviour
    {
        private const string PanelObjectName = "PanelRankings";
        private const string OpenButtonName = "RankingsButton";
        private const string CloseButtonName = "ReturnButton";
        private const string TabInternationalName = "TabInternationalImage";
        private const string TabRegionalName = "TabRegionalImage";
        private const string ListTextName = "ListArenaText";
        private const string StatusTextName = "StatusText";
        private const string ErrorTextName = "ErrorText";
        private const string ContinentDropdownName = "ContinentDropdown";

        private static readonly string[] ContinentLabels =
        {
            "America", "Europe", "Africa", "Asia", "Oceania"
        };

        private static readonly string[] ContinentValues =
        {
            "america", "europe", "africa", "asia", "oceania"
        };

        [Header("Panel overlay")]
        [SerializeField] private GameObject panelRoot;

        [Header("Clics (Image o RawImage)")]
        [SerializeField] private Graphic openImage;
        [SerializeField] private Graphic closeImage;
        [SerializeField] private Graphic tabInternationalImage;
        [SerializeField] private Graphic tabRegionalImage;

        [Header("Textos")]
        [SerializeField] private TMP_Text listArenaText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text errorText;
        [SerializeField] private TMP_Dropdown continentDropdown;

        [Header("API")]
        [SerializeField] private int limit = 10;

        private bool _wired;
        private bool _regional;
        private int _requestId;
        private readonly StringBuilder _listBuilder = new StringBuilder(1024);

        private void Awake()
        {
            ResolveBindings();
            FillContinentDropdown();
            WireClicks();

            if (panelRoot != null)
                panelRoot.SetActive(false);

            ClearMessages();
            if (listArenaText != null)
                listArenaText.text = "";
        }

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        public void Open()
        {
            ResolveBindings();
            FillContinentDropdown();
            WireClicks();
            if (panelRoot == null)
            {
                Debug.LogError("[RankingsPanelController] No encuentro PanelRankings.");
                return;
            }

            if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
                return;

            PanelTransitionController.EnsureInstance().Transition(() =>
            {
                var mainMenu = FindNamed("PanelMainMenu");
                if (mainMenu != null)
                    mainMenu.SetActive(false);

                _regional = false;
                panelRoot.SetActive(true);
                panelRoot.transform.SetAsLastSibling();
                PaintTabEmphasis();
                Refresh();
                CapsuleArena.Core.Audio.MusicService.EnsureInstance().PlayRankings();
            });
        }

        public void Close()
        {
            if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
                return;

            PanelTransitionController.EnsureInstance().Transition(() =>
            {
                _requestId++;
                ClearMessages();
                if (listArenaText != null)
                    listArenaText.text = "";

                if (panelRoot != null)
                    panelRoot.SetActive(false);

                var mainMenu = FindNamed("PanelMainMenu");
                if (mainMenu != null)
                    mainMenu.SetActive(true);

                CapsuleArena.Core.Audio.MusicService.EnsureInstance().PlayMenus();
            });
        }

        public void ShowInternational()
        {
            if (!IsOpen)
                return;
            _regional = false;
            PaintTabEmphasis();
            Refresh();
        }

        public void ShowRegional()
        {
            if (!IsOpen)
                return;
            _regional = true;
            PaintTabEmphasis();
            Refresh();
        }

        private void Refresh()
        {
            ClearMessages();
            if (listArenaText != null)
                listArenaText.text = "";

            var session = AuthSession.Instance;
            if (session == null || !session.IsAuthenticated)
            {
                SetError("Inicia sesion para ver el ranking.");
                return;
            }

            SetStatus("Cargando...");
            int id = ++_requestId;
            var api = AccountApiClient.EnsureInstance();

            if (_regional)
            {
                if (!TryGetSelectedContinent(out string continent))
                {
                    SetError("Selecciona un continente.");
                    return;
                }

                api.GetRegionalRanking(session.Token, continent, limit, result => OnRankingLoaded(id, result));
            }
            else
            {
                api.GetInternationalRanking(session.Token, limit, result => OnRankingLoaded(id, result));
            }
        }

        private void OnRankingLoaded(int requestId, AccountApiResult<RankingResponseDto> result)
        {
            if (requestId != _requestId || !IsOpen)
                return;

            if (result == null || !result.ok || result.data == null)
            {
                if (listArenaText != null)
                    listArenaText.text = "";
                SetError(result != null && !string.IsNullOrWhiteSpace(result.userMessage)
                    ? result.userMessage
                    : "No se pudo cargar el ranking.");
                return;
            }

            var entries = result.data.entries;
            if (entries == null || entries.Length == 0)
            {
                if (listArenaText != null)
                    listArenaText.text = "";
                SetStatus("No hay clasificados.");
                return;
            }

            PaintList(entries, AuthSession.Instance != null ? AuthSession.Instance.UserId : null);

            if (_regional)
            {
                string continent = ContinentLabelOf(result.data.continent);
                SetStatus($"Regional — {continent}");
            }
            else
            {
                SetStatus("Internacional");
            }
        }

        private void PaintList(RankingEntryDto[] entries, string currentUserId)
        {
            if (listArenaText == null)
                return;

            listArenaText.textWrappingMode = TextWrappingModes.NoWrap;
            listArenaText.overflowMode = TextOverflowModes.Overflow;

            _listBuilder.Length = 0;
            int count = Mathf.Min(entries.Length, Mathf.Max(1, limit));
            for (int i = 0; i < count; i++)
            {
                var e = entries[i];
                if (e == null)
                    continue;

                string name = Truncate(string.IsNullOrWhiteSpace(e.displayName) ? "—" : e.displayName.Trim(), 18);
                string line =
                    $"{e.rank,2}  {name,-18}  {e.points,4}  {e.wins,3}  {e.draws,3}  {e.losses,3}";

                bool mine = !string.IsNullOrEmpty(currentUserId) && e.userId == currentUserId;
                if (mine)
                    _listBuilder.Append("<color=#FFD24A>");

                _listBuilder.Append("<mspace=0.58em>");
                _listBuilder.Append(line);
                _listBuilder.Append("</mspace>");

                if (mine)
                    _listBuilder.Append("</color>");

                if (i < count - 1)
                    _listBuilder.Append('\n');
            }

            listArenaText.text = _listBuilder.ToString();
        }

        private void PaintTabEmphasis()
        {
            if (tabInternationalImage != null)
                tabInternationalImage.color = _regional ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
            if (tabRegionalImage != null)
                tabRegionalImage.color = _regional ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
        }

        private void ResolveBindings()
        {
            if (panelRoot == null)
                panelRoot = FindNamed(PanelObjectName);

            Transform root = panelRoot != null ? panelRoot.transform : null;

            if (openImage == null)
                openImage = FindGraphicAnywhere(OpenButtonName);

            if (root == null)
                return;

            if (closeImage == null)
                closeImage = FindGraphic(root, CloseButtonName);
            if (tabInternationalImage == null)
                tabInternationalImage = FindGraphic(root, TabInternationalName);
            if (tabRegionalImage == null)
                tabRegionalImage = FindGraphic(root, TabRegionalName);
            if (listArenaText == null)
                listArenaText = FindTmp(root, ListTextName);
            if (statusText == null)
                statusText = FindTmp(root, StatusTextName);
            if (errorText == null)
                errorText = FindTmp(root, ErrorTextName);
            if (continentDropdown == null)
                continentDropdown = FindDropdown(root, ContinentDropdownName);
        }

        private void WireClicks()
        {
            if (_wired)
                return;

            // RankingsButton se abre desde MainMenuController.OpenRankings (EventTrigger).
            WireGraphicClick(closeImage, Close);
            WireGraphicClick(tabInternationalImage, ShowInternational);
            WireGraphicClick(tabRegionalImage, ShowRegional);
            if (continentDropdown != null)
                continentDropdown.onValueChanged.AddListener(_ => OnContinentChanged());
            _wired = true;
        }

        private void FillContinentDropdown()
        {
            if (continentDropdown == null)
                return;

            if (continentDropdown.options.Count != ContinentLabels.Length)
            {
                continentDropdown.ClearOptions();
                continentDropdown.AddOptions(new List<string>(ContinentLabels));
                continentDropdown.value = 1;
            }

            continentDropdown.RefreshShownValue();
        }

        private void OnContinentChanged()
        {
            if (!IsOpen || !_regional)
                return;
            Refresh();
        }

        private bool TryGetSelectedContinent(out string continent)
        {
            continent = null;
            if (continentDropdown == null)
                return false;
            int i = continentDropdown.value;
            if (i < 0 || i >= ContinentValues.Length)
                return false;
            continent = ContinentValues[i];
            return true;
        }

        private static string ContinentLabelOf(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "region";
            string key = value.Trim().ToLowerInvariant();
            for (int i = 0; i < ContinentValues.Length; i++)
            {
                if (ContinentValues[i] == key)
                    return ContinentLabels[i];
            }

            return value;
        }

        private static void WireGraphicClick(Graphic graphic, UnityAction onClick)
        {
            if (graphic == null || onClick == null)
                return;

            graphic.raycastTarget = true;

            var trigger = graphic.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = graphic.gameObject.AddComponent<EventTrigger>();

            trigger.triggers.RemoveAll(e => e.eventID == EventTriggerType.PointerClick);
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => onClick.Invoke());
            trigger.triggers.Add(entry);
        }

        private void SetStatus(string msg)
        {
            if (statusText != null)
                statusText.text = msg ?? "";
        }

        private void SetError(string msg)
        {
            if (statusText != null)
                statusText.text = "";
            if (errorText != null)
                errorText.text = msg ?? "";
            Debug.LogWarning($"[RankingsPanelController] {msg}");
        }

        private void ClearMessages()
        {
            if (statusText != null)
                statusText.text = "";
            if (errorText != null)
                errorText.text = "";
        }

        private static string Truncate(string value, int max)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= max)
                return value;
            if (max <= 1)
                return value.Substring(0, max);
            return value.Substring(0, max - 1) + "…";
        }

        private static GameObject FindNamed(string exactName)
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null)
                    continue;
                var found = FindChildByName(canvases[i].transform, exactName);
                if (found != null)
                    return found.gameObject;
            }

            return null;
        }

        private static Graphic FindGraphicAnywhere(string exactName)
        {
            var go = FindNamed(exactName);
            return go != null ? go.GetComponent<Graphic>() : null;
        }

        private static Graphic FindGraphic(Transform root, string exactName)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic == null || graphic is TMP_Text)
                    continue;
                if (graphic.gameObject.name.Trim() == exactName)
                    return graphic;
            }

            return null;
        }

        private static TMP_Dropdown FindDropdown(Transform root, string exactName)
        {
            foreach (var dropdown in root.GetComponentsInChildren<TMP_Dropdown>(true))
            {
                if (dropdown != null && dropdown.gameObject.name.Trim() == exactName)
                    return dropdown;
            }

            return null;
        }

        private static TMP_Text FindTmp(Transform root, string exactName)
        {
            foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp != null && tmp.gameObject.name.Trim() == exactName)
                    return tmp;
            }

            return null;
        }

        private static Transform FindChildByName(Transform root, string exactName)
        {
            if (root.name == exactName)
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildByName(root.GetChild(i), exactName);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
