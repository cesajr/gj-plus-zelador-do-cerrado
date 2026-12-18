// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controlador unificado da Arma Purificadora (TPS e FPS):
/// - Mantém a arma invisível antes da coleta e fora da animação Pistol_Idle;
/// - Em TPS, crava a arma na pose local exata (-0.137, 1.241, 0.218), rotação (270, 91.2785187, 0) e escala (1, 1, 1);
/// - Em FPS, mantém a mesma orientação base alinhada à câmera sem distorção;
/// - Mantém o PurifierVFX e o feixe de purificação mirando livremente para cima, baixo e laterais.
/// </summary>
[DefaultExecutionOrder(100)]
public class PurifierEmitter : MonoBehaviour
{
    public enum TpsWeaponAnchorMode
    {
        OffsetLocalDoPlayer,
        SeguirMaoDireitaAnimator
    }

    [Header("Input (Novo Input System)")]
    [Tooltip("Action 'Player/Purify' (Botão Esquerdo do Mouse)")]
    [SerializeField] private InputActionReference purifyAction;

    [Header("Modelo 3D da Arma — TPS e FPS")]
    [Tooltip("Arraste Arma_Purificadora (filha direta de Player_Survivalist, FORA de Modelo_Survivalist).")]
    [SerializeField] private Transform weaponModel;

    [Tooltip("OffsetLocalDoPlayer posiciona na coordenada exata relativa ao Player_Survivalist.")]
    [SerializeField] private TpsWeaponAnchorMode tpsAnchorMode = TpsWeaponAnchorMode.OffsetLocalDoPlayer;

    [Tooltip("Posição local exata da arma em TPS quando Pistol_Idle está ativa.")]
    [SerializeField] private Vector3 tpsPlayerLocalOffset = new Vector3(-0.136999995f, 1.24100006f, 0.217999995f);

    [Tooltip("Rotação local exata da arma em TPS (e rotação base em FPS).")]
    [SerializeField] private Vector3 weaponRotationOffset = new Vector3(270f, 91.2785187f, 0f);

    [Tooltip("Escala fixa mantida na arma ao aparecer.")]
    [SerializeField] private Vector3 weaponLocalScale = Vector3.one;

    [Tooltip("Deixe DESMARCADO para manter a rotação exata (270, 91.2785187, 0) na mão. O spray PurifierVFX continua mirando livremente para cima/baixo.")]
    [SerializeField] private bool followCameraPitchInTps = false;

    [Tooltip("Usado apenas se Tps Anchor Mode = SeguirMaoDireitaAnimator.")]
    [SerializeField] private Vector3 tpsHandOffset = Vector3.zero;

    [Tooltip("Posição local da arma relativa à câmera quando estiver em 1ª pessoa (FPS).")]
    [SerializeField] private Vector3 fpsWeaponOffset = new Vector3(0.26f, -0.22f, 0.55f);

    [Min(1f)] [SerializeField] private float weaponAimSpeed = 28f;

    [Header("Visual — Partículas e Pontos de Saída")]
    [SerializeField] private ParticleSystem purifierParticles;
    [Tooltip("Opcional: VFX separado só para o ponto de impacto. NUNCA arraste o próprio PurifierVFX aqui.")]
    [SerializeField] private ParticleSystem impactParticles;
    [Tooltip("Ponto de saída do jato na ponta da arma (Ponto_Disparo, filho de Arma_Purificadora).")]
    [SerializeField] private Transform tpsNozzleAnchor;
    [Tooltip("Opcional: ponto separado de 1ª pessoa (usado apenas se Ponto_Disparo não for filho da arma).")]
    [SerializeField] private Transform fpsNozzleAnchor;
    [Tooltip("Deixe (0,0,0) para VFX padrão em +Z. Use (0,180,0) apenas se o prefab emitir para trás.")]
    [SerializeField] private Vector3 vfxRotationOffset = Vector3.zero;

    [Header("Auto-Loop das Partículas")]
    [SerializeField] private bool autoConfigureParticleLoop = true;
    [Min(1f)] [SerializeField] private float minParticleEmissionRate = 80f;

    [Header("Animação e Visibilidade (Layer 1 — Pistol_Idle)")]
    [Tooltip("Nome exato da Layer 1 criada no Animator com UpperBody_Mask.")]
    [SerializeField] private string purifyLayerName = "PurifyLayer";
    [Tooltip("Nome exato do estado de animação no Animator (também aceita 'Pistol Idle' automaticamente).")]
    [SerializeField] private string pistolIdleStateName = "Pistol_Idle";
    [Tooltip("Peso mínimo da PurifyLayer para exibir a arma (0.15 = aparece assim que os braços sobem).")]
    [Range(0.05f, 0.95f)] [SerializeField] private float minLayerWeightToShowWeapon = 0.15f;
    [Tooltip("Se marcado, exige que o estado ativo na PurifyLayer seja Pistol_Idle / Pistol Idle.")]
    [SerializeField] private bool verifyExactStateName = true;
    [Tooltip("Velocidade de transição (fade) para erguer e abaixar os braços.")]
    [SerializeField] private float animLayerBlendSpeed = 13f;
    [Tooltip("Se marcado, também ativa Pistol_Idle e mostra a arma ao segurar a mira (Botão Direito).")]
    [SerializeField] private bool alsoActivatePoseWhileAiming = false;

    [Header("Parâmetros do Jato Purificador")]
    [Tooltip("Alcance máximo do jato em metros.")]
    [SerializeField] private float purifyRange = 14f;
    [Tooltip("Raio (largura) do feixe de purificação em metros.")]
    [SerializeField] private float purifyBeamRadius = 0.45f;
    [Tooltip("Pontos de purificação aplicados por segundo enquanto o jato encosta no alvo.")]
    [SerializeField] private float purifyRatePerSecond = 45f;
    [Tooltip("Layers que o jato pode atingir (o próprio player já é ignorado via código).")]
    [SerializeField] private LayerMask purifiableLayerMask = ~0;

    [Header("Comportamento e Diagnóstico")]
    [Tooltip("Se marcado, só dispara o jato enquanto segura o botão de mira (Botão Direito).")]
    [SerializeField] private bool requireAimToPurify = false;
    [SerializeField] private bool debugLogs = false;

    public bool IsPurifying { get; private set; }
    public bool IsWeaponVisible { get; private set; }

    public event Action<bool> OnPurifyingStateChanged;
    public event Action<IPurifiable, Vector3> OnPurifyingTarget;

    private readonly RaycastHit[] _aimHits = new RaycastHit[16];
    private readonly RaycastHit[] _beamHits = new RaycastHit[64];
    private readonly List<Renderer> _weaponRenderers = new List<Renderer>();

    private InputAction _runtimePurifyAction;
    private PlayerInput _playerInput;
    private Animator _animator;
    private Transform _rightHandBone;
    private int _purifyLayerIndex = -1;

    private Camera _mainCamera;
    private ThirdPersonController _thirdPersonController;
    private AimCameraController _aimController;
    private CameraPerspectiveSwitcher _perspectiveSwitcher;
    private PlayerPurifierUnlock _purifierUnlock;
    private PlayerHealth _playerHealth;

    private bool _initialized;
    private bool _particlesConfigured;
    private float _sprayDistance;
    private const float SpraySpeed = 32f;

    private bool IsInFirstPerson => _perspectiveSwitcher != null && _perspectiveSwitcher.IsFirstPerson;
    private bool HasPurifier => _purifierUnlock == null || _purifierUnlock.PossuiPurificador;

    private void Awake()
    {
        EnsureInitialized();
        SetWeaponVisible(false, force: true);
    }

    private void Start()
    {
        EnsureInitialized();
        ValidateReferences();
        StopParticlesImmediate();
        SetWeaponVisible(false, force: true);
    }

    private void OnEnable()
    {
        EnsureInitialized();

        if (_purifierUnlock != null)
            _purifierUnlock.OnEstadoAlterado += HandleUnlockStateChanged;

        if (_runtimePurifyAction != null && !_runtimePurifyAction.enabled)
            _runtimePurifyAction.Enable();

        SetWeaponVisible(IsPistolIdleActive(), force: true);
    }

    private void OnDisable()
    {
        if (_purifierUnlock != null)
            _purifierUnlock.OnEstadoAlterado -= HandleUnlockStateChanged;

        SetPurifying(false);

        if (_animator != null && _purifyLayerIndex >= 0)
            _animator.SetLayerWeight(_purifyLayerIndex, 0f);

        SetWeaponVisible(false, force: true);
    }

    private void EnsureInitialized()
    {
        if (!_initialized)
        {
            _mainCamera = Camera.main;
            _playerInput = GetComponent<PlayerInput>();
            _animator = GetComponent<Animator>();
            _thirdPersonController = GetComponent<ThirdPersonController>();
            _aimController = GetComponent<AimCameraController>();
            _perspectiveSwitcher = GetComponent<CameraPerspectiveSwitcher>();
            _purifierUnlock = GetComponent<PlayerPurifierUnlock>();
            _playerHealth = GetComponent<PlayerHealth>();

            ResolveAnimatorLayerAndHandBone();
            CacheWeaponRenderers();
            _initialized = true;
        }

        if (_runtimePurifyAction == null)
            ResolvePurifyAction();

        if (autoConfigureParticleLoop && !_particlesConfigured && purifierParticles != null)
            ConfigureParticlesLoop();
    }

    private void CacheWeaponRenderers()
    {
        _weaponRenderers.Clear();
        if (weaponModel == null) return;

        Renderer[] allRenderers = weaponModel.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < allRenderers.Length; i++)
        {
            if (allRenderers[i] is MeshRenderer || allRenderers[i] is SkinnedMeshRenderer)
            {
                _weaponRenderers.Add(allRenderers[i]);
            }
        }
    }

    private void SetWeaponVisible(bool visible, bool force = false)
    {
        if (!force && IsWeaponVisible == visible)
            return;

        IsWeaponVisible = visible;

        if (weaponModel == null)
            return;

        if (visible && !weaponModel.gameObject.activeSelf)
            weaponModel.gameObject.SetActive(true);

        if (_weaponRenderers.Count == 0)
            CacheWeaponRenderers();

        for (int i = 0; i < _weaponRenderers.Count; i++)
        {
            if (_weaponRenderers[i] != null)
                _weaponRenderers[i].enabled = visible;
        }
    }

    private void HandleUnlockStateChanged(bool unlocked)
    {
        if (!unlocked)
        {
            SetPurifying(false);
            SetWeaponVisible(false, force: true);
        }
    }

    private void ResolvePurifyAction()
    {
        if (purifyAction == null || purifyAction.action == null) return;

        if (_playerInput != null && _playerInput.actions != null)
            _runtimePurifyAction = _playerInput.actions.FindAction(purifyAction.action.id);

        if (_runtimePurifyAction == null)
            _runtimePurifyAction = purifyAction.action;

        if (!_runtimePurifyAction.enabled)
            _runtimePurifyAction.Enable();
    }

    private void ResolveAnimatorLayerAndHandBone()
    {
        if (_animator == null) return;

        if (!string.IsNullOrEmpty(purifyLayerName))
            _purifyLayerIndex = _animator.GetLayerIndex(purifyLayerName);

        if (_purifyLayerIndex < 0 && _animator.layerCount > 1)
        {
            _purifyLayerIndex = 1;
            Debug.LogWarning($"[PurifierEmitter] Layer '{purifyLayerName}' não encontrada; usando Layer 1 como fallback.", this);
        }

        if (_animator.isHuman)
            _rightHandBone = _animator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    private void ConfigureParticlesLoop()
    {
        ParticleSystem[] sistemas = purifierParticles.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < sistemas.Length; i++)
        {
            ParticleSystem ps = sistemas[i];
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.stopAction = ParticleSystemStopAction.None;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(main.maxParticles, 500);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            if (emission.rateOverTimeMultiplier <= 0.01f)
                emission.rateOverTime = new ParticleSystem.MinMaxCurve(minParticleEmissionRate);
        }

        _particlesConfigured = true;

        // Emite na boca do cano, não espalhado pelo volume de um cone comprido.
        var sprayMain = purifierParticles.main;
        sprayMain.startSpeed = SpraySpeed;
        sprayMain.startLifetime = purifyRange / SpraySpeed;
        sprayMain.startSize3D = false;
        sprayMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.18f);
        sprayMain.startColor = new Color(0.55f, 0.88f, 1f, 0.95f);
        sprayMain.scalingMode = ParticleSystemScalingMode.Shape;
        sprayMain.gravityModifier = 0f;
        // A curva herdada nascia em zero e quase apagava as gotas menores.
        var spraySize = purifierParticles.sizeOverLifetime;
        spraySize.enabled = true;
        spraySize.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.4f)));
        var sprayColor = purifierParticles.colorOverLifetime;
        sprayColor.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        sprayColor.color = fade;
        var sprayRenderer = purifierParticles.GetComponent<ParticleSystemRenderer>();
        if (sprayRenderer != null)
        {
            sprayRenderer.enabled = true;
            sprayRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sprayRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            sprayRenderer.velocityScale = 0.015f;
            sprayRenderer.lengthScale = 2f;
        }
        var sprayShape = purifierParticles.shape;
        sprayShape.enabled = true;
        sprayShape.shapeType = ParticleSystemShapeType.Cone;
        sprayShape.position = Vector3.zero;
        sprayShape.rotation = Vector3.zero;
        sprayShape.scale = Vector3.one;
        sprayShape.angle = 1.2f;
        sprayShape.radius = 0.035f;
        var sprayEmission = purifierParticles.emission;
        sprayEmission.rateOverTime = 320f;
        var collision = purifierParticles.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.collidesWith = purifiableLayerMask;
        collision.lifetimeLoss = 1f;
    }

    private void ValidateReferences()
    {
        if (_runtimePurifyAction == null)
            Debug.LogError("[PurifierEmitter] 'Purify Action' não está atribuída no Inspector! Arraste 'Player/Purify'.", this);

        if (purifierParticles == null)
            Debug.LogError("[PurifierEmitter] 'Purifier Particles' não está atribuído no Inspector! Arraste 'PurifierVFX'.", this);

        if (weaponModel != null && weaponModel.parent != transform)
            Debug.LogWarning($"[PurifierEmitter] '{weaponModel.name}' não é filha direta de '{name}'. Mova-a para dentro de '{name}' para manter a pose local exata.", this);
    }

    private void Update()
    {
        if (!HasPurifier || Time.timeScale <= 0.01f || (_playerHealth != null && _playerHealth.EstaMorto))
        {
            SetPurifying(false);
            UpdatePurifyAnimationLayer();
            SetWeaponVisible(false);
            return;
        }

        if (_runtimePurifyAction == null)
        {
            ResolvePurifyAction();
            if (_runtimePurifyAction == null) return;
        }

        bool isPurifyHeld = _runtimePurifyAction.IsPressed();
        bool canPurify = isPurifyHeld && (!requireAimToPurify || (_aimController != null && _aimController.IsAiming));

        SetPurifying(canPurify);
        UpdatePurifyAnimationLayer();
    }

    private void LateUpdate()
    {
        if (!HasPurifier || Time.timeScale <= 0.01f || (_playerHealth != null && _playerHealth.EstaMorto))
        {
            SetWeaponVisible(false);
            return;
        }

        if (_mainCamera == null)
            _mainCamera = Camera.main;

        if (_mainCamera == null)
            return;

        bool pistolIdleActive = IsInFirstPerson || IsPistolIdleActive();
        bool justBecameVisible = pistolIdleActive && !IsWeaponVisible;

        if (!pistolIdleActive && !IsPurifying)
        {
            SetWeaponVisible(false);
            return;
        }

        Vector3 aimPoint = CalculateFreshCameraAimPoint();

        if (pistolIdleActive)
        {
            UpdateWeaponPoseAndAim(aimPoint, snapImmediately: justBecameVisible);
            SetWeaponVisible(true);
        }
        else
        {
            SetWeaponVisible(false);
            return;
        }

        if (!IsPurifying)
            return;

        Transform activeNozzle = GetActiveNozzleAnchor();
        if (activeNozzle == null) return;

        Vector3 sprayDirection = CalculateSafeSprayDirection(activeNozzle.position, aimPoint);
        _sprayDistance = purifyRange;
        ApplyPurificationBeam(activeNozzle.position, sprayDirection);
        AlignParticlesToTarget(activeNozzle.position, sprayDirection);
        if (purifierParticles != null && !purifierParticles.isPlaying)
            purifierParticles.Play(true);
    }

    private bool IsPistolIdleActive()
    {
        if (!HasPurifier)
            return false;

        if (_animator == null || _purifyLayerIndex < 0)
            return IsPurifying || (alsoActivatePoseWhileAiming && _aimController != null && _aimController.IsAiming);

        float layerWeight = _animator.GetLayerWeight(_purifyLayerIndex);
        if (layerWeight < minLayerWeightToShowWeapon)
            return false;

        if (!verifyExactStateName)
            return true;

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(_purifyLayerIndex);
        if (MatchesPistolIdleState(current))
            return true;

        if (_animator.IsInTransition(_purifyLayerIndex))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(_purifyLayerIndex);
            if (MatchesPistolIdleState(next))
                return true;
        }

        return false;
    }

    private bool MatchesPistolIdleState(AnimatorStateInfo stateInfo)
    {
        if (!string.IsNullOrEmpty(pistolIdleStateName) && stateInfo.IsName(pistolIdleStateName))
            return true;

        return stateInfo.IsName("Pistol_Idle") || stateInfo.IsName("Pistol Idle");
    }

    private void UpdateWeaponPoseAndAim(Vector3 aimPoint, bool snapImmediately)
    {
        if (weaponModel == null)
            return;

        weaponModel.localScale = weaponLocalScale;
        Quaternion baseRotationOffset = Quaternion.Euler(weaponRotationOffset);

        if (IsInFirstPerson)
        {
            // Modo FPS: usa a rotação limpa da câmera + offset base do .fbx (sem distorção por gimbal lock)
            weaponModel.position = _mainCamera.transform.TransformPoint(fpsWeaponOffset);
            weaponModel.rotation = Quaternion.LookRotation(
                CalculateSafeSprayDirection(weaponModel.position, aimPoint), _mainCamera.transform.up) * baseRotationOffset;
            return;
        }

        // Modo TPS — Ancoragem pelo osso da mão direita (opcional)
        if (tpsAnchorMode == TpsWeaponAnchorMode.SeguirMaoDireitaAnimator && _rightHandBone != null)
        {
            Quaternion targetRot = Quaternion.LookRotation(
                CalculateSafeSprayDirection(_rightHandBone.position, aimPoint), Vector3.up) * baseRotationOffset;
            AplicarRotacaoSuaveOuInstantanea(targetRot, snapImmediately);
            // Gira ao redor da empunhadura, preservando o contato com a mão.
            Vector3 gripOffset = Quaternion.Inverse(baseRotationOffset) * tpsHandOffset;
            weaponModel.position = _rightHandBone.position + weaponModel.rotation * gripOffset;
            return;
        }

        // Modo TPS exato: Position (-0.137, 1.241, 0.218), Rotation (270, 91.2785187, 0), Scale (1, 1, 1)
        if (weaponModel.parent == transform)
        {
            weaponModel.localPosition = tpsPlayerLocalOffset;

            if (!followCameraPitchInTps)
            {
                weaponModel.localRotation = baseRotationOffset;
                return;
            }

            // Se followCameraPitchInTps for ativado manualmente, aplica apenas pitch vertical limpo sobre a pose base
            Vector3 localDir = transform.InverseTransformDirection(CalculateSafeSprayDirection(weaponModel.position, aimPoint));
            float pitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.85f, 0.85f)) * Mathf.Rad2Deg;
            Quaternion targetLocalRot = Quaternion.Euler(pitch, 0f, 0f) * baseRotationOffset;

            if (snapImmediately)
                weaponModel.localRotation = targetLocalRot;
            else
                weaponModel.localRotation = Quaternion.Slerp(weaponModel.localRotation, targetLocalRot, 1f - Mathf.Exp(-weaponAimSpeed * Time.deltaTime));
        }
        else
        {
            weaponModel.position = transform.TransformPoint(tpsPlayerLocalOffset);
            weaponModel.rotation = transform.rotation * baseRotationOffset;
        }
    }

    private void AplicarRotacaoSuaveOuInstantanea(Quaternion targetRot, bool snapImmediately)
    {
        if (snapImmediately)
        {
            weaponModel.rotation = targetRot;
            return;
        }

        float blend = 1f - Mathf.Exp(-weaponAimSpeed * Time.deltaTime);
        weaponModel.rotation = Quaternion.Slerp(weaponModel.rotation, targetRot, blend);
    }

    private Vector3 CalculateFreshCameraAimPoint()
    {
        Ray ray = _mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float maxDist = Mathf.Max(purifyRange * 2.5f, 40f);
        float minDist = IsInFirstPerson ? 0.4f : 2.2f;

        int count = Physics.RaycastNonAlloc(
            ray,
            _aimHits,
            maxDist,
            purifiableLayerMask,
            QueryTriggerInteraction.Collide
        );

        float closestDist = maxDist;
        Vector3 bestPoint = ray.GetPoint(maxDist);

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _aimHits[i];
            Collider col = hit.collider;
            if (col == null) continue;
            if (hit.distance < minDist || hit.distance >= closestDist) continue;
            if (col.transform.root == transform.root) continue;

            if (col.isTrigger && col.GetComponentInParent<IPurifiable>() == null)
                continue;

            closestDist = hit.distance;
            bestPoint = hit.point;
        }

        return bestPoint;
    }

    private void UpdatePurifyAnimationLayer()
    {
        if (_animator == null || _purifyLayerIndex < 0) return;

        bool shouldPlayPose = HasPurifier &&
            (IsPurifying || (alsoActivatePoseWhileAiming && _aimController != null && _aimController.IsAiming));

        float targetWeight = shouldPlayPose ? 1f : 0f;
        float currentWeight = _animator.GetLayerWeight(_purifyLayerIndex);
        float nextWeight = Mathf.Lerp(currentWeight, targetWeight, Time.deltaTime * animLayerBlendSpeed);

        if (Mathf.Abs(nextWeight - targetWeight) < 0.005f)
            nextWeight = targetWeight;

        _animator.SetLayerWeight(_purifyLayerIndex, nextWeight);
    }

    private void SetPurifying(bool active)
    {
        if (IsPurifying == active) return;

        IsPurifying = active;

        if (_thirdPersonController != null)
            _thirdPersonController.SetPurifyStrafe(IsPurifying);

        if (debugLogs)
            Debug.Log($"[PurifierEmitter] Spray {(IsPurifying ? "LIGADO" : "DESLIGADO")}", this);

        if (purifierParticles != null)
        {
            if (IsPurifying)
            {
                if (!purifierParticles.gameObject.activeSelf)
                    purifierParticles.gameObject.SetActive(true);

                Transform nozzle = GetActiveNozzleAnchor();
                if (nozzle != null)
                    purifierParticles.transform.position = nozzle.position;

                // LateUpdate inicia a emissão depois de posicionar arma e bico.
            }
            else
            {
                purifierParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (!IsPurifying && impactParticles != null && impactParticles.isPlaying)
            impactParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        OnPurifyingStateChanged?.Invoke(IsPurifying);
    }

    private Transform GetActiveNozzleAnchor()
    {
        if (weaponModel != null && tpsNozzleAnchor != null && tpsNozzleAnchor.IsChildOf(weaponModel))
            return tpsNozzleAnchor;

        if (IsInFirstPerson && fpsNozzleAnchor != null)
            return fpsNozzleAnchor;

        return tpsNozzleAnchor != null ? tpsNozzleAnchor : transform;
    }

    private Vector3 CalculateSafeSprayDirection(Vector3 nozzlePosition, Vector3 aimPoint)
    {
        Vector3 toTarget = aimPoint - nozzlePosition;

        if (_mainCamera == null) _mainCamera = Camera.main;

        if (_mainCamera != null && (toTarget.sqrMagnitude < 0.04f || Vector3.Dot(toTarget.normalized, _mainCamera.transform.forward) < 0.1f))
            return _mainCamera.transform.forward;

        return toTarget.normalized;
    }

    private void AlignParticlesToTarget(Vector3 nozzlePosition, Vector3 sprayDirection)
    {
        if (purifierParticles == null) return;

        purifierParticles.transform.position = nozzlePosition;
        purifierParticles.transform.rotation =
            Quaternion.LookRotation(sprayDirection, Vector3.up) * Quaternion.Euler(vfxRotationOffset);
        var main = purifierParticles.main;
        main.startLifetime = Mathf.Max(0.01f, _sprayDistance / SpraySpeed);
    }

    private void ApplyPurificationBeam(Vector3 origin, Vector3 direction)
    {
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            purifyBeamRadius,
            direction,
            _beamHits,
            purifyRange,
            purifiableLayerMask,
            QueryTriggerInteraction.Collide
        );

        for (int i = 1; i < hitCount; i++)
        {
            RaycastHit chave = _beamHits[i];
            int j = i - 1;
            while (j >= 0 && _beamHits[j].distance > chave.distance)
            {
                _beamHits[j + 1] = _beamHits[j];
                j--;
            }
            _beamHits[j + 1] = chave;
        }

        // acha o primeiro solido (chao, arvore). mancha fica deitada no chao,
        // entao conta mesmo se o solido for pego antes, por isso a tolerancia
        int solidIndex = -1;
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = _beamHits[i].collider;
            if (c == null || c.isTrigger || c.transform.root == transform.root) continue;
            solidIndex = i;
            break;
        }
        float solidDistance = solidIndex >= 0 ? _beamHits[solidIndex].distance : float.PositiveInfinity;
        const float groundTolerance = 1.5f;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _beamHits[i];
            Collider col = hit.collider;
            if (col == null || col.transform.root == transform.root) continue;
            if (hit.distance > solidDistance + groundTolerance) break;

            IPurifiable purifiable = col.GetComponentInParent<IPurifiable>();
            if (purifiable == null || purifiable.IsPurified) continue;

            Vector3 hitPoint = hit.point != Vector3.zero ? hit.point : col.bounds.center;
            Vector3 hitNormal = hit.normal != Vector3.zero ? hit.normal : -direction;
            _sprayDistance = Vector3.Distance(origin, hitPoint);

            UpdateImpactEffect(true, hitPoint, hitNormal);
            purifiable.Purify(purifyRatePerSecond * Time.deltaTime, hitPoint);
            OnPurifyingTarget?.Invoke(purifiable, hitPoint);
            return;
        }

        if (solidIndex >= 0)
        {
            RaycastHit solid = _beamHits[solidIndex];
            _sprayDistance = Vector3.Distance(origin, solid.point);
            UpdateImpactEffect(true, solid.point, solid.normal);
            return;
        }

        UpdateImpactEffect(false, Vector3.zero, Vector3.up);
    }

    private void UpdateImpactEffect(bool show, Vector3 position, Vector3 normal)
    {
        if (impactParticles == null) return;

        if (show)
        {
            if (!impactParticles.gameObject.activeSelf)
                impactParticles.gameObject.SetActive(true);

            impactParticles.transform.position = position;
            impactParticles.transform.rotation = Quaternion.LookRotation(normal);

            if (!impactParticles.isPlaying)
                impactParticles.Play(true);
        }
        else if (impactParticles.isPlaying)
        {
            impactParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void StopParticlesImmediate()
    {
        if (purifierParticles != null)
            purifierParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (impactParticles != null)
            impactParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>
    /// Atalho nos três pontinhos (⋮) do componente para gravar a pose exata sem perder suas outras referências.
    /// </summary>
    [ContextMenu("Aplicar Pose Exata da Arma (TPS)")]
    private void AplicarPoseExataArmaTps()
    {
        tpsAnchorMode = TpsWeaponAnchorMode.OffsetLocalDoPlayer;
        tpsPlayerLocalOffset = new Vector3(-0.136999995f, 1.24100006f, 0.425000012f);
        weaponRotationOffset = new Vector3(270f, 91.2785187f, 0f);
        weaponLocalScale = Vector3.one;
        followCameraPitchInTps = false;

        if (weaponModel != null && weaponModel.parent == transform)
        {
            weaponModel.localPosition = tpsPlayerLocalOffset;
            weaponModel.localRotation = Quaternion.Euler(weaponRotationOffset);
            weaponModel.localScale = weaponLocalScale;
        }

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[PurifierEmitter] Pose exata TPS aplicada: Pos(-0.137, 1.241, 0.218), Rot(270, 91.2785187, 0), Scale(1, 1, 1), FollowCameraPitch=false.", this);
    }

    private void OnDrawGizmosSelected()
    {
        Transform nozzle = tpsNozzleAnchor != null ? tpsNozzleAnchor : transform;
        Gizmos.color = new Color(0.2f, 0.9f, 0.7f, 0.6f);
        Vector3 endPoint = nozzle.position + nozzle.forward * purifyRange;
        Gizmos.DrawLine(nozzle.position, endPoint);
        Gizmos.DrawWireSphere(endPoint, purifyBeamRadius);
    }
}
