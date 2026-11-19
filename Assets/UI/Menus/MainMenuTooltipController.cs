using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapsuleArena.UI.Menus
{
    /// <summary>
    /// Controlador de accesibilidad para mostrar descripciones contextuales (Tooltips) en un banner inferior
    /// cuando el cursor se sitúa sobre los iconos interactivos de PanelMainMenu.
    /// </summary>
    public sealed class MainMenuTooltipController : MonoBehaviour
    {
        private const string MainMenuPanelName = "PanelMainMenu";
        private const string BannerObjectName = "TooltipBanner";

        [Serializable]
        public struct TooltipEntry
        {
            public string buttonName;
            public string alternateName;
            [TextArea(1, 3)]
            public string description;
        }

        [SerializeField] private GameObject panelMainMenu;
        [SerializeField] private GameObject tooltipBanner;
        [SerializeField] private TMP_Text tooltipText;

        [SerializeField] private List<TooltipEntry> entries = new List<TooltipEntry>
        {
            new TooltipEntry
            {
                buttonName = "ClosetButton",
                description = "Vestuario, personaliza tu Player"
            },
            new TooltipEntry
            {
                buttonName = "RankingsButton",
                description = "Tablas de puntuación"
            },
            new TooltipEntry
            {
                buttonName = "MusicSwitch",
                alternateName = "MusicSwtich",
                description = "Desactiva/Activa la música"
            },
            new TooltipEntry
            {
                buttonName = "ConfigButton",
                description = "Menú de Configuracion y Mapa de controles"
            },
            new TooltipEntry
            {
                buttonName = "DisconnectButton",
                description = "Cierra la Sesión actual y vuelve a pantalla de Login"
            },
            new TooltipEntry
            {
                buttonName = "QuitButton",
                description = "Cierra la App"
            },
            new TooltipEntry
            {
                buttonName = "PlayButton",
                description = "Crea o Unete a una partida de CapsuleArena"
            }
        };

        private bool _wired;

        private void Awake()
        {
            ResolveReferences();
            WireTooltips();
            HideTooltip();
        }

        private void OnDisable()
        {
            HideTooltip();
        }

        private void ResolveReferences()
        {
            if (panelMainMenu == null)
                panelMainMenu = FindInCanvases(MainMenuPanelName);

            Transform searchRoot = panelMainMenu != null ? panelMainMenu.transform : transform;

            if (tooltipBanner == null)
            {
                Transform bannerTransform = FindDirectOrFirstChildByName(searchRoot, BannerObjectName);
                if (bannerTransform == null)
                {
                    var foundGlobal = FindInCanvases(BannerObjectName);
                    if (foundGlobal != null)
                        bannerTransform = foundGlobal.transform;
                }

                if (bannerTransform != null)
                    tooltipBanner = bannerTransform.gameObject;
            }

            if (tooltipBanner != null && tooltipText == null)
            {
                tooltipText = tooltipBanner.GetComponentInChildren<TMP_Text>(true);
            }

            // Evitar que el propio banner o su texto intercepten el ratón
            if (tooltipBanner != null)
            {
                var graphics = tooltipBanner.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < graphics.Length; i++)
                {
                    if (graphics[i] != null)
                        graphics[i].raycastTarget = false;
                }
            }
        }

        private void WireTooltips()
        {
            if (_wired)
                return;

            Transform root = panelMainMenu != null ? panelMainMenu.transform : transform;
            if (root == null)
                return;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                Transform target = FindChildIgnoreCase(root, entry.buttonName);
                if (target == null && !string.IsNullOrWhiteSpace(entry.alternateName))
                    target = FindChildIgnoreCase(root, entry.alternateName);

                if (target == null)
                    continue;

                AttachHoverEvents(target.gameObject, entry.description);
            }

            _wired = true;
        }

        private void AttachHoverEvents(GameObject targetGo, string message)
        {
            if (targetGo == null)
                return;

            var graphic = targetGo.GetComponent<Graphic>();
            if (graphic != null)
                graphic.raycastTarget = true;

            var hover = targetGo.GetComponent<TooltipHoverRelay>();
            if (hover == null)
                hover = targetGo.AddComponent<TooltipHoverRelay>();

            hover.Initialize(this, message);
        }

        public void ShowTooltip(string message)
        {
            if (tooltipBanner == null)
                ResolveReferences();

            if (tooltipText != null)
                tooltipText.text = message;

            if (tooltipBanner != null && !tooltipBanner.activeSelf)
                tooltipBanner.SetActive(true);
        }

        public void HideTooltip()
        {
            if (tooltipBanner != null && tooltipBanner.activeSelf)
                tooltipBanner.SetActive(false);
        }

        private static GameObject FindInCanvases(string targetName)
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null)
                    continue;
                var found = FindChildIgnoreCase(canvases[i].transform, targetName);
                if (found != null)
                    return found.gameObject;
            }
            return null;
        }

        private static Transform FindDirectOrFirstChildByName(Transform root, string targetName)
        {
            if (root == null)
                return null;

            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (string.Equals(child.name.Trim(), targetName, StringComparison.OrdinalIgnoreCase))
                    return child;
            }

            return FindChildIgnoreCase(root, targetName);
        }

        private static Transform FindChildIgnoreCase(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName))
                return null;

            if (string.Equals(root.name.Trim(), targetName, StringComparison.OrdinalIgnoreCase))
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildIgnoreCase(root.GetChild(i), targetName);
                if (found != null)
                    return found;
            }

            return null;
        }
    }

    /// <summary>
    /// Receptor ligero de puntero que no depende de EventTrigger, evitando que scripts
    /// como ClosetPanelController.StripConflictingTriggers borren los eventos de tooltip.
    /// </summary>
    public sealed class TooltipHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private MainMenuTooltipController _controller;
        private string _message;

        public void Initialize(MainMenuTooltipController controller, string message)
        {
            _controller = controller;
            _message = message;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_controller != null)
                _controller.ShowTooltip(_message);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_controller != null)
                _controller.HideTooltip();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_controller != null)
                _controller.HideTooltip();
        }
    }
}
