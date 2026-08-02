using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using CapsuleArena.Core.Profile;
using CapsuleArena.Core.Profile.Models;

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
    /// - Al abrir: carga datos desde UserDataManager (JSON local).
    /// - El jugador elige 1 de 4 cápsulas. Si no elige, queda la 0 (Standard).
    /// - displayName es ÚNICO por cuenta (no por cápsula).
    /// - Al guardar: escribe en profiles/{userId}.json vía UserDataManager.
    /// </summary>
    public sealed class ClosetPanelController : MonoBehaviour
    {
        [Header("Panel overlay")]
        [Tooltip("GameObject raíz del formulario del armario (se activa/desactiva).")]
        [SerializeField] private GameObject panelRoot;

        [Header("Main Menu entry (Images clicables)")]
        [Tooltip("Image del menú principal que abre este panel.")]
        [SerializeField] private Image openImage;

        [Tooltip("Image para cerrar el panel (X / Volver).")]
        [SerializeField] private Image closeImage;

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

        [Header("Labels por defecto (si no asignas capsuleLabels)")]
        [SerializeField] private string[] defaultSlotNames =
        {
            "Standard",
            "Capsule 2",
            "Capsule 3",
            "Capsule 4"
        };

        // Selección temporal en UI (aún no guardada hasta Apply / TrySetActiveSlot)
        private int _pendingSlotIndex = UserProfile.DefaultActiveSlotIndex;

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

            // Enlaza clics sobre Images (añade Button en runtime si hace falta)
            WireImageClick(openImage, Open);
            WireImageClick(closeImage, Close);
            WireImageClick(saveNameImage, OnSaveNameClicked);
            WireImageClick(applyImage, OnApplyClicked);

            // Cada Image de cápsula selecciona su índice (0..3)
            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                int captured = i; // captura local para el lambda
                if (capsuleImages != null && i < capsuleImages.Length)
                    WireImageClick(capsuleImages[i], () => OnCapsuleClicked(captured));
            }

            // Estado inicial: panel cerrado (el Main Menu queda visible debajo)
            if (panelRoot != null)
                panelRoot.SetActive(false);

            ClearMessages();
            RefreshSlotLabels();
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

            _pendingSlotIndex = data.ActiveSlotIndex;
            if (_pendingSlotIndex < 0 || _pendingSlotIndex >= UserProfile.SlotCount)
                _pendingSlotIndex = UserProfile.DefaultActiveSlotIndex;

            if (displayNameInput != null)
                displayNameInput.text = data.DisplayName ?? "";

            PaintSelectionHighlights();
            SetStatus("Elige tu capsula activa y tu nombre publico.");

            if (panelRoot == null)
            {
                SetError("panelRoot no asignado. Arrastra PanelCloset en el Inspector.");
                return;
            }

            panelRoot.SetActive(true);
        }

        /// <summary>
        /// Cierra el panel overlay. No guarda cambios pendientes.
        /// </summary>
        public void Close()
        {
            ClearMessages();

            if (panelRoot == null)
            {
                Debug.LogError("[ClosetPanelController] Close() falló: panelRoot es null. Asigna PanelCloset.");
                return;
            }

            // Solo desactiva el overlay del armario, NUNCA el UIController.
            panelRoot.SetActive(false);
            Debug.Log($"[ClosetPanelController] Close -> '{panelRoot.name}' SetActive(false)");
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

            string label = GetSlotLabel(slotIndex);
            SetStatus($"Seleccionada: {label} (slot {slotIndex}). Pulsa Aplicar para guardar.");
        }

        private void OnSaveNameClicked()
        {
            ClearMessages();

            var data = UserDataManager.Instance;
            if (data == null || !data.IsLoaded)
            {
                SetError("Perfil no disponible.");
                return;
            }

            string name = displayNameInput != null ? displayNameInput.text : "";
            if (!data.TrySetDisplayName(name, out string error))
            {
                SetError(error);
                return;
            }

            SetStatus($"Nombre guardado: {data.DisplayName}");
        }

        private void OnApplyClicked()
        {
            ClearMessages();

            var data = UserDataManager.Instance;
            if (data == null || !data.IsLoaded)
            {
                SetError("Perfil no disponible.");
                return;
            }

            string name = displayNameInput != null ? displayNameInput.text : "";
            if (!data.TrySetDisplayName(name, out string nameError))
            {
                SetError(nameError);
                return;
            }

            int slot = _pendingSlotIndex;
            if (slot < 0 || slot >= UserProfile.SlotCount)
                slot = UserProfile.DefaultActiveSlotIndex;

            if (!data.TrySetActiveSlot(slot, out string slotError))
            {
                SetError(slotError);
                return;
            }

            SetStatus($"Guardado. Nombre={data.DisplayName} | Capsula={GetSlotLabel(data.ActiveSlotIndex)}");
            Close();
        }

        private void HandleProfileChanged(UserProfile profile)
        {
            if (!IsOpen || profile == null)
                return;

            _pendingSlotIndex = profile.activeSlotIndex;
            if (displayNameInput != null && !displayNameInput.isFocused)
                displayNameInput.text = profile.displayName ?? "";

            PaintSelectionHighlights();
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

        private void RefreshSlotLabels()
        {
            if (capsuleLabels == null)
                return;

            for (int i = 0; i < capsuleLabels.Length && i < UserProfile.SlotCount; i++)
            {
                if (capsuleLabels[i] != null)
                    capsuleLabels[i].text = GetSlotLabel(i);
            }
        }

        private string GetSlotLabel(int slotIndex)
        {
            if (defaultSlotNames != null &&
                slotIndex >= 0 &&
                slotIndex < defaultSlotNames.Length &&
                !string.IsNullOrWhiteSpace(defaultSlotNames[slotIndex]))
            {
                return defaultSlotNames[slotIndex];
            }

            return slotIndex == 0 ? "Standard" : $"Capsule {slotIndex + 1}";
        }

        private void SetStatus(string msg)
        {
            if (statusText != null)
                statusText.text = msg ?? "";
        }

        private void SetError(string msg)
        {
            if (errorText != null)
                errorText.text = msg ?? "";

            Debug.LogWarning($"[ClosetPanelController] {msg}");
        }

        private void ClearMessages()
        {
            if (statusText != null) statusText.text = "";
            if (errorText != null) errorText.text = "";
        }
    }
}
