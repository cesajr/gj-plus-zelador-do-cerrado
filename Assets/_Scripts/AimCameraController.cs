// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controla mira (ADS) em 3ª e 1ª pessoa, troca de ombro (Q), redução de sensibilidade,
/// Raycast 3D filtrado pelo centro da tela (AimWorldPosition) e visibilidade da Crosshair.
/// Anexe ao GameObject Player_Survivalist dentro da Prefab Variant PlayerSystem_Survivalist.
/// </summary>
public class AimCameraController : MonoBehaviour
{
    [Header("Input (Novo Input System)")]
    [Tooltip("Action 'Player/Aim' (Botão Direito do Mouse)")]
    [SerializeField] private InputActionReference aimAction;

    [Tooltip("Action 'Player/SwitchShoulder' (Tecla Q)")]
    [SerializeField] private InputActionReference switchShoulderAction;

    [Header("Câmera de Mira — 3ª Pessoa (Priority 20 / FOV 30 / Distance 2.5)")]
    [SerializeField] private GameObject aimCamObject;
    [SerializeField] private CinemachineThirdPersonFollow aimThirdPersonFollow;

    [Header("Zoom de Mira — 1ª Pessoa (FPS)")]
    [Tooltip("Arraste a Cam_FirstPerson da Hierarchy.")]
    [SerializeField] private CinemachineCamera firstPersonCamera;
    [SerializeField] private float fpsNormalFov = 72f;
    [SerializeField] private float fpsAimFov = 35f;
    [SerializeField] private float fpsZoomSpeed = 14f;

    [Header("Sensibilidade da Câmera")]
    [SerializeField] private float normalSensitivity = 1.0f;
    [SerializeField] private float aimSensitivity = 0.45f;

    [Header("Mira 3D (Raycast pelo Centro da Tela)")]
    [Tooltip("Selecione tudo, EXCETO a layer 'Player' e 'Ignore Raycast' (o player já é ignorado via código).")]
    [SerializeField] private LayerMask aimColliderLayerMask = ~0;
    [SerializeField] private float aimMaxDistance = 200f;
    [SerializeField] private float aimRotateSpeed = 20f;
    [Tooltip("Opcional: esfera sem Collider para visualizar no mundo onde a mira acerta.")]
    [SerializeField] private Transform aimDebugTransform;

    [Header("Crosshair (UI)")]
    [Tooltip("Arraste o objeto Crosshair de dentro do HUD_PlayerCanvas.")]
    [SerializeField] private GameObject crosshairUI;
    [Tooltip("Mantém a crosshair sempre visível em 1ª pessoa.")]
    [SerializeField] private bool alwaysShowCrosshairInFPS = true;
    [Tooltip("Em 3ª pessoa, exibe a crosshair apenas enquanto segura o botão de mira.")]
    [SerializeField] private bool showCrosshairOnlyWhileAimingInTPS = false;

    [Header("Troca de Ombro — 3ª Pessoa (0 = Esquerdo, 1 = Direito)")]
    [SerializeField] private bool startRightShoulder = true;
    [SerializeField] private float shoulderSwitchSpeed = 10f;
    [SerializeField] private bool switchShoulderOnlyWhileAiming = false;

    public bool IsAiming { get; private set; }
    public bool IsRightShoulder { get; private set; }

    /// <summary>
    /// Ponto exato no mundo 3D sob o centro da tela (funciona em 1ª e 3ª pessoa).
    /// </summary>
    public Vector3 AimWorldPosition { get; private set; }

    public event Action<bool> OnAimChanged;
    public event Action<bool> OnShoulderChanged;

    private readonly RaycastHit[] _aimRaycastBuffer = new RaycastHit[16];

    private InputAction _runtimeAimAction;
    private InputAction _runtimeSwitchShoulderAction;
    private PlayerInput _playerInput;

    private float _targetCameraSide;
    private Camera _mainCamera;
    private ThirdPersonController _thirdPersonController;
    private CameraPerspectiveSwitcher _perspectiveSwitcher;

    private bool IsInFirstPerson => _perspectiveSwitcher != null && _perspectiveSwitcher.IsFirstPerson;

    private void Awake()
    {
        _mainCamera = Camera.main;
        _playerInput = GetComponent<PlayerInput>();
        _thirdPersonController = GetComponent<ThirdPersonController>();
        _perspectiveSwitcher = GetComponent<CameraPerspectiveSwitcher>();

        if (aimThirdPersonFollow == null && aimCamObject != null)
        {
            aimThirdPersonFollow = aimCamObject.GetComponent<CinemachineThirdPersonFollow>();
        }
    }

    private void Start()
    {
        ResolveInputActions();

        IsRightShoulder = startRightShoulder;
        _targetCameraSide = IsRightShoulder ? 1f : 0f;

        if (aimThirdPersonFollow != null)
        {
            aimThirdPersonFollow.CameraSide = _targetCameraSide;
        }

        if (firstPersonCamera != null)
        {
            var lens = firstPersonCamera.Lens;
            lens.FieldOfView = fpsNormalFov;
            firstPersonCamera.Lens = lens;
        }

        SetAiming(false, forceUpdate: true);
    }

    private void OnEnable()
    {
        if (_perspectiveSwitcher != null)
        {
            _perspectiveSwitcher.OnPerspectiveChanged += OnPerspectiveChanged;
        }

        GameSettings.GarantirCarregado();
        GameSettings.OnConfiguracoesAlteradas += RefreshAimState;
        RefreshAimState();
    }

    private void OnDisable()
    {
        if (_perspectiveSwitcher != null)
        {
            _perspectiveSwitcher.OnPerspectiveChanged -= OnPerspectiveChanged;
        }
        GameSettings.OnConfiguracoesAlteradas -= RefreshAimState;
    }

    private void ResolveInputActions()
    {
        _runtimeAimAction = ResolveSingleAction(aimAction);
        _runtimeSwitchShoulderAction = ResolveSingleAction(switchShoulderAction);
    }

    private InputAction ResolveSingleAction(InputActionReference reference)
    {
        if (reference == null || reference.action == null) return null;

        InputAction resolved = null;
        if (_playerInput != null && _playerInput.actions != null)
        {
            resolved = _playerInput.actions.FindAction(reference.action.id);
        }

        if (resolved == null)
        {
            resolved = reference.action;
        }

        if (!resolved.enabled)
        {
            resolved.Enable();
        }

        return resolved;
    }

    private void Update()
    {
        if (Time.timeScale <= 0.01f)
        {
            if (IsAiming)
                SetAiming(false);
            return;
        }

        if (_runtimeAimAction == null && aimAction != null)
        {
            ResolveInputActions();
        }

        if (_runtimeAimAction != null)
        {
            SetAiming(_runtimeAimAction.IsPressed());
        }

        if (_runtimeSwitchShoulderAction != null && _runtimeSwitchShoulderAction.WasPressedThisFrame())
        {
            TrySwitchShoulder();
        }

        UpdateShoulderTransition();
        UpdateFirstPersonZoom();
        UpdateAimWorldPosition();

        // Em 3ª pessoa mirando, alinha o tronco ao ponto do Raycast para compensar o desvio do ombro
        if (IsAiming && !IsInFirstPerson)
        {
            RotateCharacterTowardsAimTarget();
        }
    }

    private void TrySwitchShoulder()
    {
        if (IsInFirstPerson) return;
        if (switchShoulderOnlyWhileAiming && !IsAiming) return;

        IsRightShoulder = !IsRightShoulder;
        _targetCameraSide = IsRightShoulder ? 1f : 0f;
        OnShoulderChanged?.Invoke(IsRightShoulder);
    }

    private void UpdateShoulderTransition()
    {
        if (aimThirdPersonFollow == null) return;

        if (!Mathf.Approximately(aimThirdPersonFollow.CameraSide, _targetCameraSide))
        {
            aimThirdPersonFollow.CameraSide = Mathf.Lerp(
                aimThirdPersonFollow.CameraSide,
                _targetCameraSide,
                Time.deltaTime * shoulderSwitchSpeed
            );

            if (Mathf.Abs(aimThirdPersonFollow.CameraSide - _targetCameraSide) < 0.001f)
            {
                aimThirdPersonFollow.CameraSide = _targetCameraSide;
            }
        }
    }

    private void UpdateFirstPersonZoom()
    {
        if (firstPersonCamera == null) return;

        float targetFov = (IsAiming && IsInFirstPerson) ? fpsAimFov : fpsNormalFov;
        var lens = firstPersonCamera.Lens;

        if (!Mathf.Approximately(lens.FieldOfView, targetFov))
        {
            lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, targetFov, Time.deltaTime * fpsZoomSpeed);

            if (Mathf.Abs(lens.FieldOfView - targetFov) < 0.05f)
            {
                lens.FieldOfView = targetFov;
            }

            firstPersonCamera.Lens = lens;
        }
    }

    private void UpdateAimWorldPosition()
    {
        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;
            if (_mainCamera == null) return;
        }

        Vector2 screenCenterPoint = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Ray ray = _mainCamera.ScreenPointToRay(screenCenterPoint);

        int hits = Physics.RaycastNonAlloc(
            ray,
            _aimRaycastBuffer,
            aimMaxDistance,
            aimColliderLayerMask,
            QueryTriggerInteraction.Collide
        );

        float closestDist = aimMaxDistance;
        Vector3 bestPoint = ray.GetPoint(aimMaxDistance);
        float minDist = IsInFirstPerson ? 0.35f : 2.0f;

        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = _aimRaycastBuffer[i];
            Collider col = hit.collider;

            if (col == null) continue;
            if (hit.distance < minDist || hit.distance >= closestDist) continue;
            if (col.transform.root == transform.root) continue;

            // Ignora triggers ambientais (AguaRio / Redoma), mas aceita triggers IPurifiable (ManchaPoluicao)
            if (col.isTrigger && col.GetComponentInParent<IPurifiable>() == null)
                continue;

            closestDist = hit.distance;
            bestPoint = hit.point;
        }

        AimWorldPosition = bestPoint;

        if (aimDebugTransform != null)
        {
            aimDebugTransform.position = AimWorldPosition;
        }
    }

    private void RotateCharacterTowardsAimTarget()
    {
        Vector3 worldAimTarget = AimWorldPosition;
        worldAimTarget.y = transform.position.y;

        Vector3 aimDirection = worldAimTarget - transform.position;
        if (aimDirection.sqrMagnitude > 0.01f)
        {
            transform.forward = Vector3.Lerp(transform.forward, aimDirection.normalized, Time.deltaTime * aimRotateSpeed);
        }
    }

    private void OnPerspectiveChanged(bool isFirstPerson)
    {
        RefreshAimState();
    }

    public void SetAiming(bool aiming, bool forceUpdate = false)
    {
        if (!forceUpdate && IsAiming == aiming) return;

        IsAiming = aiming;
        RefreshAimState();
        OnAimChanged?.Invoke(IsAiming);
    }

    private void RefreshAimState()
    {
        bool useThirdPersonAimCam = IsAiming && !IsInFirstPerson;

        if (aimCamObject != null)
        {
            aimCamObject.SetActive(useThirdPersonAimCam);
        }

        UpdateCrosshairVisibility();

        if (_thirdPersonController != null)
        {
            float baseSensitivity = IsAiming ? aimSensitivity : normalSensitivity;
            _thirdPersonController.SetSensitivity(baseSensitivity * GameSettings.SensibilidadeMouse);

            if (IsInFirstPerson)
            {
                _thirdPersonController.SetStrafeMode(true);
                _thirdPersonController.SetRotateOnMove(true);
            }
            else if (IsAiming)
            {
                _thirdPersonController.SetStrafeMode(true);
                _thirdPersonController.SetRotateOnMove(false);
            }
            else
            {
                bool defaultTpsStrafe = _perspectiveSwitcher != null && _perspectiveSwitcher.StrafeInThirdPerson;
                _thirdPersonController.SetRotateOnMove(true);
                _thirdPersonController.SetStrafeMode(defaultTpsStrafe);
            }
        }
    }

    private void UpdateCrosshairVisibility()
    {
        if (crosshairUI == null) return;

        bool shouldShow = IsInFirstPerson
            ? (alwaysShowCrosshairInFPS || IsAiming)
            : (!showCrosshairOnlyWhileAimingInTPS || IsAiming);

        crosshairUI.SetActive(shouldShow);
    }
}