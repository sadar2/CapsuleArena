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
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Controlador del panel del armario y vestidor de cÃ¡psulas (Closet) en Scene_MainMenu.
    /// Permite al jugador personalizar su identidad y apariencia antes de entrar a las partidas:
    /// - Modificar su nombre pÃºblico (displayName Ãºnico en la base de datos para chat, clasificaciones y HUD).
    /// - Elegir entre 4 ranuras de cÃ¡psula (slot 0: Standard por defecto; slots 1 a 3: variantes cosmÃ©ticas).
    /// - Visualizar feedback visual instantÃ¡neo (escalado y brillo de la cÃ¡psula seleccionada).
    /// - Guardar los cambios directamente en el backend mediante PUT /me/profile a travÃ©s de UserDataManager.
    /// - Cerrar y abrir el panel con animaciones de fundido suave mediante PanelTransitionController.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "PanelCloset" (o componente del menÃº principal) en Scene_MainMenu.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - panelRoot: GameObject raÃ­z del panel overlay que se activa/desactiva.
    /// - openImage / closeImage / cancelImage: GrÃ¡ficos de apertura y cierre del armario.
    /// - displayNameInput: Campo de texto para escribir el nuevo nombre pÃºblico.
    /// - capsuleImages: Arreglo de 4 componentes Image que representan cada ranura de cÃ¡psula.
    /// - selectedHighlights: Objetos de resaltado visual sobre la cÃ¡psula activa.
    /// - applyImage: BotÃ³n para persistir los cambios y cerrar el armario.
    /// =================================================================================================
    /// </summary>
    public sealed class ClosetPanelController : MonoBehaviour
    {
        [Header("Panel overlay")]
        [Tooltip("GameObject raÃ­z del formulario del armario (se activa/desactiva).")]
        [SerializeField] private GameObject panelRoot;

        [Header("Main Menu entry (Images clicables)")]
        [Tooltip("Image del menÃº principal que abre este panel.")]
        [SerializeField] private Image openImage;

        [Tooltip("Image para cerrar el panel (Return / Volver).")]
        [SerializeField] private Image closeImage;

        [Tooltip("Opcional: otra Image que tambiÃ©n cierra (Quit / Cancel).")]
        [SerializeField] private Image cancelImage;

        [Header("Display Name (Ãºnico por cuenta)")]
        [Tooltip("Campo donde el jugador escribe su nombre pÃºblico (chat, marcadores, etc.).")]
        [SerializeField] private TMP_InputField displayNameInput;

        [Tooltip("Opcional: Image que guarda solo el nombre sin cerrar el panel.")]
        [SerializeField] private Image saveNameImage;

        [Header("Capsule slots (siempre 4 Images)")]
        [Tooltip("Images de las 4 cÃ¡psulas. Ãndice 0 = Standard. Arrastra aquÃ­ componentes Image.")]
        [SerializeField] private Image[] capsuleImages = new Image[UserProfile.SlotCount];

        [Tooltip("Etiquetas opcionales bajo cada cÃ¡psula (Standard, Slot 2...).")]
        [SerializeField] private TMP_Text[] capsuleLabels = new TMP_Text[UserProfile.SlotCount];

        [Tooltip("Marcas visuales de selecciÃ³n (mismo orden que capsuleImages). Opcional.")]
        [SerializeField] private GameObject[] selectedHighlights = new GameObject[UserProfile.SlotCount];

        [Header("Actions / Feedback")]
        [Tooltip("Image Aplicar: guarda nombre + slot activo y cierra el panel.")]
        [SerializeField] private Image applyImage;

        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text errorText;

        [Header("Labels por defecto (si el catÃ¡logo no tiene displayName)")]
        [SerializeField] private string[] defaultSlotNames =
        {
            "Standard",
            "Red",
            "Blue",
            "Green"
        };

        private int _pendingSlotIndex = UserProfile.DefaultActiveSlotIndex;
        private CapsuleModelCatalog _catalog;
        private bool _busy;

        private void Awake()
        {
            if (panelRoot == null)
            {
                Debug.LogError(
                    "[ClosetPanelController] panelRoot no asignado. " +
                    "Arrastra PanelCloset aquÃ­. Sin eso, Open/Close no pueden mostrar/ocultar el panel.");
            }

            _catalog = CapsuleModelCatalog.LoadDefault();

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

            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                int captured = i;
                if (capsuleImages != null && i < capsuleImages.Length && capsuleImages[i] != null)
                {
                    StripConflictingTriggers(capsuleImages[i].gameObject);
                    WireImageClick(capsuleImages[i], () => OnCapsuleClicked(captured));
                }
            }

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

        /// <summary>
        /// Despliega el panel del armario cargando la informaciÃ³n activa del perfil de usuario.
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

        /// <summary>Cierra el panel del armario sin guardar cambios no confirmados.</summary>
        public void Close()
        {
            if (panelRoot == null)
            {
                Debug.LogError("[ClosetPanelController] Close() fallÃ³: panelRoot es null. Asigna PanelCloset.");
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

        /// <summary>Indica si el panel estÃ¡ actualmente visible.</summary>
        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        /// <summary>Responde al clic sobre una miniatura de cÃ¡psula seleccionÃ¡ndola temporalmente.</summary>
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

        /// <summary>
        /// Guarda el nombre y la ranura activa en el backend mediante UserDataManager.SaveClosetToServer.
        /// </summary>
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

            if (displayNameInput != null && !displayNameInput.isFocused)
                displayNameInput.text = profile.displayName ?? "";

            PaintSelectionHighlights();
            RefreshSlotVisuals();
            PaintSelectionEmphasis();
        }

        /// <summary>
        /// Hace que un Graphic Image reciba eventos de clic agregÃ¡ndole un Button con transiciÃ³n None si no lo tiene.
        /// </summary>
        private static void WireImageClick(Image image, UnityAction onClick)
        {
            if (image == null || onClick == null)
                return;

            if (!image.raycastTarget)
            {
                image.raycastTarget = true;
                Debug.Log($"[ClosetPanelController] Raycast Target activado en '{image.name}'.");
            }

            var button = image.GetComponent<Button>();
            if (button == null)
            {
                button = image.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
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

        /// <summary>Aplica escala 1.08x y color blanco a la cÃ¡psula elegida, atenuando las demÃ¡s en gris.</summary>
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
        }

        private string GetSlotLabel(int slotIndex)
        {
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

        private void SetStatus(string msg) => WriteTmpOrInput(statusText, msg);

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