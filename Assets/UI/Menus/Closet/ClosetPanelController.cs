using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using CapsuleArena.Core.Profile;
using CapsuleArena.Core.Profile.Models;
using CapsuleArena.UI;

namespace CapsuleArena.UI.Menus.Closet
{
    /// <summary>
    /// Controlador del panel "Armario / Closet" del menú principal.
    ///
    /// CÓMO SE USA EN LA ESCENA (Fase B):
    /// 1) En Scene_MainMenu crea un GameObject PanelCloset (hijo del Canvas).
    /// 2) Déjalo desactivado por defecto (overlay cerrado).
    /// 3) Añade este script al PanelCloset (o a un hijo).
    /// 4) Asigna en el Inspector IMÁGENES (UnityEngine.UI.Image), no Buttons:
    ///    - panelRoot           → GameObject del panel overlay
    ///    - openImage           → Image del Main Menu que abre el armario
    ///    - closeImage          → Image X / Volver
    ///    - displayNameInput    → TMP_InputField del nombre público
    ///    - saveNameImage       → Image "Guardar nombre" (opcional)
    ///    - capsuleImages[4]    → 4 Images (slot 0..3). El 0 es Standard.
    ///    - capsuleLabels[4]    → textos opcionales
    ///    - selectedHighlights  → marcas de selección (opcional)
    ///    - applyImage          → Image Aplicar (opcional)
    ///    - statusText / errorText
    ///
    /// IMPORTANTE:
    /// - En cada Image, deja "Raycast Target" ACTIVADO (si no, no recibe clics).
    /// - Este script añade un Button invisible en runtime si hace falta,
    ///   para poder escuchar el clic sin que tengas que convertir la Image en Button a mano.
    /// - No hace falta cablear OnClick en el Inspector: lo hace Awake().
    ///
    /// COMPORTAMIENTO:
    /// - Al abrir: carga datos desde UserDataManager (servidor + caché local).
    /// - El jugador elige 1 de 4 cápsulas. Si no elige, queda la 0 (Standard).
    /// - displayName es ÚNICO por cuenta (no por cápsula).
    /// - Al guardar: PUT /me/profile (Postgres). El JSON local es solo caché.
    /// </summary>
    public sealed class ClosetPanelController : MonoBehaviour
    {
        [Header("Panel overlay")]
        [Tooltip("GameObject raíz del formulario del armario (se activa/desactiva).")]
        [SerializeField] private GameObject panelRoot;

        [Header("Main Menu entry (Images clicables)")]
        [Tooltip("Image del menú principal que abre este panel.")]
        [SerializeField] private Image openImage;

        [Tooltip("Image para cerrar el panel (Return / Volver).")]
        [SerializeField] private Image closeImage;

        [Tooltip("Opcional: otra Image que también cierra (Quit / Cancel).")]
        [SerializeField] private Image cancelImage;

        [Header("Display Name (único por cuenta)")]
        [Tooltip("Campo donde el jugador escribe su nombre público (chat, marcadores, etc.).")]
        [SerializeField] private TMP_InputField displayNameInput;

        [Tooltip("Opcional: Image que guarda solo el nombre sin cerrar el panel.")]
        [SerializeField] private Image saveNameImage;

        [Header("Capsule slots (siempre 4 Images)")]
        [Tooltip("Images de las 4 cápsulas. Índice 0 = Standard. Arrastra aquí componentes Image.")]
        [SerializeField] private Image[] capsuleImages = new Image[UserProfile.SlotCount];

        [Tooltip("Etiquetas opcionales bajo cada cápsula (Standard, Slot 2...).")]
        [SerializeField] private TMP_Text[] capsuleLabels = new TMP_Text[UserProfile.SlotCount];

        [Tooltip("Marcas visuales de selección (mismo orden que capsuleImages). Opcional.")]
        [SerializeField] private GameObject[] selectedHighlights = new GameObject[UserProfile.SlotCount];

        [Header("Actions / Feedback")]
        [Tooltip("Image Aplicar: guarda nombre + slot activo y cierra el panel.")]
        [SerializeField] private Image applyImage;

        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text errorText;

        [Header("Labels por defecto (si el catálogo no tiene displayName)")]
        [SerializeField] private string[] defaultSlotNames =
        {
            "Standard",
            "Red",
            "Blue",
            "Green"
        };

        // Selección temporal en UI (aún no guardada hasta Apply / SaveClosetToServer)
        private int _pendingSlotIndex = UserProfile.DefaultActiveSlotIndex;
        private CapsuleModelCatalog _catalog;
        private bool _busy;

        private void Awake()
        {
            // IMPORTANTE:
            // Si ClosetPanelController vive en UIController (activo), panelRoot DEBE
            // apuntar a PanelCloset. Ya NO hacemos fallback a "este GameObject",
            // porque eso apagaría UIController y dejaría PanelCloset abierto.
            if (panelRoot == null)
            {
                Debug.LogError(
                    "[ClosetPanelController] panelRoot no asignado. " +
                    "Arrastra PanelCloset aquí. Sin eso, Open/Close no pueden mostrar/ocultar el panel.");
            }

            _catalog = CapsuleModelCatalog.LoadDefault();

            // Enlaza clics sobre Images (añade Button en runtime si hace falta).
            // Quita EventTriggers heredados (OpenCreation / ExitGame) antes de cablear.
            if (openImage != null) StripConflictingTriggers(openImage.gameObject);
            if (closeImage != null) StripConflictingTriggers(closeImage.gameObject);
            if (cancelImage != null) StripConflictingTriggers(cancelImage.gameObject);
            if (saveNameImage != null) StripConflictingTriggers(saveNameImage.gameObject);
            if (applyImage != null) StripConflictingTriggers(applyImage.gameObject);

            WireImageClick(openImage, Open);
            WireImageClick(closeImage, Close);
            WireImageClick(cancelImage, Close);
            WireImageClick(saveNameImage, OnSaveNameClicked);
            WireImageClick(applyImage, OnApplyClicked);

            // Cada Image de cápsula selecciona su índice (0..3)
            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                int captured = i; // captura local para el lambda
                if (capsuleImages != null && i < capsuleImages.Length && capsuleImages[i] != null)
                {
                    // Quita EventTriggers viejos (p.ej. OpenCreation al duplicar botones del menú)
                    StripConflictingTriggers(capsuleImages[i].gameObject);
                    WireImageClick(capsuleImages[i], () => OnCapsuleClicked(captured));
                }
            }

            // Estado inicial: panel cerrado (el Main Menu queda visible debajo)
            if (panelRoot != null)
                panelRoot.SetActive(false);

            ClearMessages();
            RefreshSlotVisuals();
            PaintSelectionEmphasis();
        }

        private void OnEnable()
        {
            if (UserDataManager.Instance != null)
                UserDataManager.Instance.OnProfileChanged += HandleProfileChanged;
        }

        private void OnDisable()
        {
            if (UserDataManager.Instance != null)
                UserDataManager.Instance.OnProfileChanged -= HandleProfileChanged;
        }

        // =====================================================================
        // API PÚBLICA (también usable desde un evento OnClick del Inspector)
        // =====================================================================

        /// <summary>
        /// Abre el panel del armario SOBRE el menú principal.
        /// </summary>
        public void Open()
        {
            ClearMessages();

            var data = UserDataManager.EnsureInstance();

            if (!data.IsLoaded)
            {
                if (!data.LoadOrCreateForCurrentUser())
                {
                    SetError("No hay sesion / perfil. Inicia sesion primero.");
                    return;
                }
            }

            if (panelRoot == null)
            {
                SetError("panelRoot no asignado. Arrastra PanelCloset en el Inspector.");
                return;
            }

            if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
                return;

            PanelTransitionController.EnsureInstance().Transition(() =>
            {
                _pendingSlotIndex = data.ActiveSlotIndex;
                if (_pendingSlotIndex < 0 || _pendingSlotIndex >= UserProfile.SlotCount)
                    _pendingSlotIndex = UserProfile.DefaultActiveSlotIndex;

                if (displayNameInput != null)
                    displayNameInput.text = data.DisplayName ?? "";

                PaintSelectionHighlights();
                RefreshSlotVisuals();
                PaintSelectionEmphasis();
                SetStatus("Elige tu capsula activa y tu nombre publico.");
                panelRoot.SetActive(true);
            });
        }

        /// <summary>
        /// Cierra el panel overlay. No guarda cambios pendientes.
        /// </summary>
        public void Close()
        {
            if (panelRoot == null)
            {
                Debug.LogError("[ClosetPanelController] Close() falló: panelRoot es null. Asigna PanelCloset.");
                return;
            }

            if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
                return;

            PanelTransitionController.EnsureInstance().Transition(() =>
            {
                _busy = false;
                ClearMessages();
                panelRoot.SetActive(false);
                Debug.Log($"[ClosetPanelController] Close -> '{panelRoot.name}' SetActive(false)");
            });
        }

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        // =====================================================================
        // HANDLERS DE UI
        // =====================================================================

        private void OnCapsuleClicked(int slotIndex)
        {
            ClearMessages();

            if (slotIndex < 0 || slotIndex >= UserProfile.SlotCount)
                slotIndex = UserProfile.DefaultActiveSlotIndex;

            _pendingSlotIndex = slotIndex;
            PaintSelectionHighlights();
            PaintSelectionEmphasis();

            string label = GetSlotLabel(slotIndex);
            string modelId = GetSlotModelId(slotIndex);
            SetStatus($"Seleccionada: {label} ({modelId}). Pulsa Aplicar para guardar.");
            Debug.Log($"[ClosetPanelController] Capsula seleccionada: slot={slotIndex} label={label} modelId={modelId}");
        }

        private void OnSaveNameClicked()
        {
            if (_busy)
                return;

            ClearMessages();

            var data = UserDataManager.Instance;
            if (data == null || !data.IsLoaded)
            {
                SetError("Perfil no disponible.");
                return;
            }

            PersistCloset(closeAfterSuccess: false);
        }

        private void OnApplyClicked()
        {
            if (_busy)
                return;

            ClearMessages();

            var data = UserDataManager.Instance;
            if (data == null || !data.IsLoaded)
            {
                SetError("Perfil no disponible.");
                return;
            }

            PersistCloset(closeAfterSuccess: true);
        }

        private void PersistCloset(bool closeAfterSuccess)
        {
            var data = UserDataManager.Instance;
            if (data == null || !data.IsLoaded)
            {
                SetError("Perfil no disponible.");
                return;
            }

            int slot = _pendingSlotIndex;
            if (slot < 0 || slot >= UserProfile.SlotCount)
                slot = UserProfile.DefaultActiveSlotIndex;

            string name = displayNameInput != null ? displayNameInput.text : "";

            _busy = true;
            SetStatus("Guardando perfil...");
            Debug.Log("[ClosetPanelController] Guardando perfil en servidor...");

            data.SaveClosetToServer(name, slot, (ok, error) =>
            {
                _busy = false;
                if (!ok)
                {
                    SetError(string.IsNullOrEmpty(error) ? "No se pudo guardar el perfil." : error);
                    return;
                }

                SetStatus($"Guardado. Nombre={data.DisplayName} | Capsula={GetSlotLabel(data.ActiveSlotIndex)} ({GetSlotModelId(data.ActiveSlotIndex)})");
                if (closeAfterSuccess)
                    Close();
            });
        }

        private void HandleProfileChanged(UserProfile profile)
        {
            if (!IsOpen || profile == null)
                return;

            // No tocar _pendingSlotIndex: la selección en UI puede no estar guardada aún.
            if (displayNameInput != null && !displayNameInput.isFocused)
                displayNameInput.text = profile.displayName ?? "";

            PaintSelectionHighlights();
            RefreshSlotVisuals();
            PaintSelectionEmphasis();
        }

        // =====================================================================
        // CLICS SOBRE IMAGE (sin convertirlas a Button a mano en el Editor)
        // =====================================================================

        /// <summary>
        /// Hace que una Image sea clicable:
        /// 1) Comprueba Raycast Target.
        /// 2) Reutiliza un Button si ya existe en el mismo GameObject.
        /// 3) Si no, añade un Button con transición None (no cambia el aspecto).
        /// 4) Suscribe el callback al onClick.
        ///
        /// Así puedes arrastrar Images al Inspector y el clic funciona igual.
        /// </summary>
        private static void WireImageClick(Image image, UnityAction onClick)
        {
            if (image == null || onClick == null)
                return;

            // Sin Raycast Target el EventSystem ignora la Image
            if (!image.raycastTarget)
            {
                image.raycastTarget = true;
                Debug.Log($"[ClosetPanelController] Raycast Target activado en '{image.name}'.");
            }

            // Button en el mismo GO: permite recibir clics de UI
            var button = image.GetComponent<Button>();
            if (button == null)
            {
                button = image.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None; // no altera el sprite/color
                button.targetGraphic = image;
            }

            button.onClick.AddListener(onClick);
        }

        private static void StripConflictingTriggers(GameObject go)
        {
            if (go == null) return;

            var trigger = go.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (trigger == null) return;

            trigger.triggers.Clear();
            Debug.Log($"[ClosetPanelController] EventTrigger limpiado en '{go.name}' (evita OpenCreation u otros).");
        }

        // =====================================================================
        // PINTADO / HELPERS
        // =====================================================================

        private void PaintSelectionHighlights()
        {
            if (selectedHighlights == null)
                return;

            for (int i = 0; i < selectedHighlights.Length && i < UserProfile.SlotCount; i++)
            {
                if (selectedHighlights[i] != null)
                    selectedHighlights[i].SetActive(i == _pendingSlotIndex);
            }
        }

        /// <summary>
        /// Feedback visual sin Highlights: la elegida a escala normal, el resto atenuada.
        /// </summary>
        private void PaintSelectionEmphasis()
        {
            if (capsuleImages == null) return;

            for (int i = 0; i < capsuleImages.Length && i < UserProfile.SlotCount; i++)
            {
                var img = capsuleImages[i];
                if (img == null) continue;

                bool selected = i == _pendingSlotIndex;
                img.color = selected ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
                img.rectTransform.localScale = selected ? Vector3.one * 1.08f : Vector3.one;
            }
        }

        private void RefreshSlotVisuals()
        {
            // No pisamos capsuleLabels ni el color de las capturas:
            // las imágenes/nombres los pones tú en el Editor (Amarilli, Rogelio...).
        }

        private string GetSlotLabel(int slotIndex)
        {
            // Prioridad: texto que pusiste en Capsule Labels (Amarilli, Rogelio...)
            if (capsuleLabels != null &&
                slotIndex >= 0 &&
                slotIndex < capsuleLabels.Length &&
                capsuleLabels[slotIndex] != null &&
                !string.IsNullOrWhiteSpace(capsuleLabels[slotIndex].text))
            {
                return capsuleLabels[slotIndex].text.Trim();
            }

            if (_catalog != null && _catalog.TryGetEntryForSlot(slotIndex, out var entry) &&
                !string.IsNullOrWhiteSpace(entry.displayName))
            {
                return entry.displayName;
            }

            string modelId = GetSlotModelId(slotIndex);
            if (_catalog != null && _catalog.TryGetEntry(modelId, out var byId) &&
                !string.IsNullOrWhiteSpace(byId.displayName))
            {
                return byId.displayName;
            }

            if (defaultSlotNames != null &&
                slotIndex >= 0 &&
                slotIndex < defaultSlotNames.Length &&
                !string.IsNullOrWhiteSpace(defaultSlotNames[slotIndex]))
            {
                return defaultSlotNames[slotIndex];
            }

            return slotIndex == 0 ? "Standard" : $"Capsule {slotIndex + 1}";
        }

        private string GetSlotModelId(int slotIndex)
        {
            var profile = UserDataManager.Instance != null ? UserDataManager.Instance.CurrentProfile : null;
            if (profile != null && profile.slots != null &&
                slotIndex >= 0 && slotIndex < profile.slots.Length &&
                profile.slots[slotIndex] != null &&
                !string.IsNullOrWhiteSpace(profile.slots[slotIndex].modelId))
            {
                return profile.slots[slotIndex].modelId;
            }

            if (_catalog != null && _catalog.TryGetEntryForSlot(slotIndex, out var entry))
                return entry.modelId;

            return slotIndex == 0 ? UserProfile.DefaultModelId : $"slot_{slotIndex}";
        }

        private void SetStatus(string msg)
        {
            WriteTmpOrInput(statusText, msg);
        }

        private void SetError(string msg)
        {
            WriteTmpOrInput(errorText, msg);
            Debug.LogWarning($"[ClosetPanelController] {msg}");
        }

        private void ClearMessages()
        {
            WriteTmpOrInput(statusText, "");
            WriteTmpOrInput(errorText, "");
        }

        /// <summary>
        /// Si Status Text apunta al Text hijo de un TMP_InputField, hay que escribir
        /// en el InputField; si no, el placeholder ("Enter text...") tapa el mensaje.
        /// </summary>
        private static void WriteTmpOrInput(TMP_Text tmp, string msg)
        {
            if (tmp == null) return;

            string value = msg ?? "";
            var input = tmp.GetComponentInParent<TMP_InputField>();
            if (input != null && input.textComponent == tmp)
            {
                input.text = value;
                return;
            }

            tmp.text = value;
        }
    }
}
