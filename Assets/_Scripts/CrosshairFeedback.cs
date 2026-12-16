using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controla a retícula dinâmica estilo FPS/Free Fire:
/// - Abre/fecha as 4 hastes conforme movimento, disparo e mira (ADS).
/// - Muda a cor (ex.: vermelho) ao mirar em um alvo IPurifiable dentro do alcance.
/// - Garante o travamento e ocultação do ponteiro do mouse durante a gameplay.
/// </summary>
public class CrosshairFeedback : MonoBehaviour
{
    [Header("Referências do Jogador")]
    [Tooltip("Arraste o Player_Survivalist da Hierarchy.")]
    [SerializeField] private CharacterController playerController;
    [SerializeField] private AimCameraController aimController;
    [SerializeField] private PurifierEmitter purifierEmitter;

    [Header("Partes da Retícula (filhos de Crosshair)")]
    [SerializeField] private RectTransform topBar;
    [SerializeField] private RectTransform bottomBar;
    [SerializeField] private RectTransform leftBar;
    [SerializeField] private RectTransform rightBar;
    [Tooltip("Arraste as 5 Images (Dot + 4 hastes) para mudar a cor juntas.")]
    [SerializeField] private Image[] reticleImages;

    [Header("Abertura Dinâmica (em pixels a partir do centro)")]
    [SerializeField] private float aimGap = 7f;
    [SerializeField] private float idleGap = 11f;
    [SerializeField] private float moveGap = 18f;
    [SerializeField] private float fireGap = 22f;
    [SerializeField] private float spreadSmoothSpeed = 14f;

    [Header("Detecção de Alvo (estilo Free Fire)")]
    [Tooltip("Mesmo alcance do PurifierEmitter (padrão 12m).")]
    [SerializeField] private float detectRange = 12f;
    [Tooltip("Selecione tudo, EXCETO 'Player' e 'Ignore Raycast'.")]
    [SerializeField] private LayerMask targetLayerMask = ~0;
    [SerializeField] private Color defaultColor = Color.white;
    [SerializeField] private Color targetColor = new Color(1f, 0.22f, 0.22f, 1f);
    [SerializeField] private float colorTransitionSpeed = 16f;

    [Header("Cursor de Gameplay")]
    [Tooltip("Trava e esconde a setinha do Windows ao iniciar a cena de jogo.")]
    [SerializeField] private bool lockAndHideCursorOnStart = true;

    private Camera _mainCamera;
    private float _currentGap;
    private Color _currentColor;

    private void Start()
    {
        _mainCamera = Camera.main;
        _currentGap = idleGap;
        _currentColor = defaultColor;

        ApplyGap(_currentGap);
        ApplyColor(_currentColor);

        if (lockAndHideCursorOnStart)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && lockAndHideCursorOnStart && Time.timeScale > 0f)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Update()
    {
        UpdateSpread();
        UpdateTargetColor();
    }

    private void UpdateSpread()
    {
        bool isAiming = aimController != null && aimController.IsAiming;
        bool isFiring = purifierEmitter != null && purifierEmitter.IsPurifying;

        float horizontalSpeed = 0f;
        if (playerController != null)
        {
            Vector3 vel = playerController.velocity;
            horizontalSpeed = new Vector2(vel.x, vel.z).magnitude;
        }

        float targetGap = idleGap;

        if (isFiring)
            targetGap = isAiming ? (aimGap + 4f) : fireGap;
        else if (isAiming)
            targetGap = aimGap;
        else if (horizontalSpeed > 0.2f)
            targetGap = moveGap;

        _currentGap = Mathf.Lerp(_currentGap, targetGap, Time.deltaTime * spreadSmoothSpeed);
        ApplyGap(_currentGap);
    }

    private void UpdateTargetColor()
    {
        bool hasValidTarget = CheckAimingAtPurifiable();
        Color desiredColor = hasValidTarget ? targetColor : defaultColor;

        _currentColor = Color.Lerp(_currentColor, desiredColor, Time.deltaTime * colorTransitionSpeed);
        ApplyColor(_currentColor);
    }

    private bool CheckAimingAtPurifiable()
    {
        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;
            if (_mainCamera == null) return false;
        }

        Ray ray = _mainCamera.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));

        if (Physics.Raycast(ray, out RaycastHit hit, detectRange, targetLayerMask, QueryTriggerInteraction.Collide))
        {
            IPurifiable purifiable = hit.collider.GetComponentInParent<IPurifiable>();
            return purifiable != null && !purifiable.IsPurified;
        }

        return false;
    }

    private void ApplyGap(float gap)
    {
        if (topBar != null) topBar.anchoredPosition = new Vector2(0f, gap);
        if (bottomBar != null) bottomBar.anchoredPosition = new Vector2(0f, -gap);
        if (leftBar != null) leftBar.anchoredPosition = new Vector2(-gap, 0f);
        if (rightBar != null) rightBar.anchoredPosition = new Vector2(gap, 0f);
    }

    private void ApplyColor(Color color)
    {
        if (reticleImages == null) return;

        for (int i = 0; i < reticleImages.Length; i++)
        {
            if (reticleImages[i] != null)
                reticleImages[i].color = color;
        }
    }
}
