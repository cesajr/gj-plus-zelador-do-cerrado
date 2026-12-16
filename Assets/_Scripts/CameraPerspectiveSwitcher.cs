using System;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Alterna entre 3ª pessoa e 1ª pessoa com a tecla V (Action ToggleView),
/// ocultando apenas a malha local do personagem em FPS (mantendo a sombra no chão).
/// </summary>
public class CameraPerspectiveSwitcher : MonoBehaviour
{
    [Header("Input (Novo Input System)")]
    [Tooltip("Action 'Player/ToggleView' (Tecla V)")]
    [SerializeField] private InputActionReference toggleViewAction;

    [Header("Câmeras Cinemachine")]
    [SerializeField] private GameObject thirdPersonCamObject;
    [SerializeField] private GameObject firstPersonCamObject;

    [Header("Visual do Personagem")]
    [Tooltip("Arraste o filho Modelo_Survivalist (NUNCA o Player_Survivalist inteiro).")]
    [SerializeField] private GameObject characterVisualRoot;

    [Header("Preferências")]
    [SerializeField] private bool startInFirstPerson = false;
    [SerializeField] private bool strafeInThirdPerson = false;

    public bool IsFirstPerson { get; private set; }
    public bool StrafeInThirdPerson => strafeInThirdPerson;

    public event Action<bool> OnPerspectiveChanged;

    private InputAction _runtimeToggleAction;
    private PlayerInput _playerInput;
    private ThirdPersonController _thirdPersonController;

    private Renderer[] _characterRenderers;
    private ShadowCastingMode[] _originalShadowModes;

    private void Awake()
    {
        _playerInput = GetComponent<PlayerInput>();
        _thirdPersonController = GetComponent<ThirdPersonController>();

        CacheCharacterRenderers();
    }

    private void Start()
    {
        ResolveToggleAction();
        ApplyPerspective(startInFirstPerson, notifyListeners: true);
    }

    private void Update()
    {
        if (_runtimeToggleAction == null)
        {
            ResolveToggleAction();
            if (_runtimeToggleAction == null) return;
        }

        if (_runtimeToggleAction.WasPressedThisFrame())
        {
            ApplyPerspective(!IsFirstPerson, notifyListeners: true);
        }
    }

    private void ResolveToggleAction()
    {
        if (toggleViewAction == null || toggleViewAction.action == null) return;

        // Prefere a cópia em runtime do PlayerInput para evitar conflito de instância
        if (_playerInput != null && _playerInput.actions != null)
        {
            _runtimeToggleAction = _playerInput.actions.FindAction(toggleViewAction.action.id);
        }

        if (_runtimeToggleAction == null)
        {
            _runtimeToggleAction = toggleViewAction.action;
        }

        if (!_runtimeToggleAction.enabled)
        {
            _runtimeToggleAction.Enable();
        }
    }

    private void CacheCharacterRenderers()
    {
        if (characterVisualRoot == null) return;

        _characterRenderers = characterVisualRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
        _originalShadowModes = new ShadowCastingMode[_characterRenderers.Length];

        for (int i = 0; i < _characterRenderers.Length; i++)
        {
            _originalShadowModes[i] = _characterRenderers[i].shadowCastingMode;
        }
    }

    public void ApplyPerspective(bool firstPerson, bool notifyListeners = true)
    {
        IsFirstPerson = firstPerson;

        if (thirdPersonCamObject != null)
            thirdPersonCamObject.SetActive(!IsFirstPerson);

        if (firstPersonCamObject != null)
            firstPersonCamObject.SetActive(IsFirstPerson);

        UpdateCharacterVisibility(IsFirstPerson);

        if (_thirdPersonController != null)
        {
            _thirdPersonController.SetStrafeMode(IsFirstPerson || strafeInThirdPerson);
        }

        if (notifyListeners)
        {
            OnPerspectiveChanged?.Invoke(IsFirstPerson);
        }
    }

    private void UpdateCharacterVisibility(bool hideBodyKeepShadow)
    {
        if (_characterRenderers == null) return;

        for (int i = 0; i < _characterRenderers.Length; i++)
        {
            if (_characterRenderers[i] == null) continue;

            _characterRenderers[i].shadowCastingMode = hideBodyKeepShadow
                ? ShadowCastingMode.ShadowsOnly
                : _originalShadowModes[i];
        }
    }
}
