// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ControladorMenuPausa : MonoBehaviour
{
    [Header("Navegação de Cenas")]
    [SerializeField] private string nomeCenaMenuPrincipal = "00_MenuPrincipal";

    [Header("Referência do Jogador (Opcional — busca automaticamente se vazio)")]
    [Tooltip("Arraste o Player_Survivalist da cena ou deixe vazio para detecção automática.")]
    [SerializeField] private ThirdPersonController controladorPlayer;

    [Header("Painéis da Interface")]
    [SerializeField] private GameObject painelPausa;
    [SerializeField] private GameObject painelConfiguracoes;

    [Header("Botões do Menu de Pausa")]
    [SerializeField] private Button botaoContinuar;
    [SerializeField] private Button botaoConfiguracoes;
    [SerializeField] private Button botaoMenuPrincipal;
    [SerializeField] private Button botaoVoltarConfig;

    [Header("Controles de Configuração")]
    [SerializeField] private Slider sliderVolume;
    [SerializeField] private Slider sliderSensibilidade;

    [Header("Entrada (New Input System)")]
    [SerializeField] private InputAction acaoPausar;

    private bool jogoPausado;

    // Módulos irmãos no mesmo GameObject do Player_Survivalist
    private StarterAssetsInputs _starterInputs;
    private AimCameraController _aimController;
    private CameraPerspectiveSwitcher _perspectiveSwitcher;
    private PurifierEmitter _purifierEmitter;

    private void Awake()
    {
        ConfigurarInputPausa();
        RegistrarEventosUI();
        ValidarReferencias();
    }

    private void OnEnable()
    {
        acaoPausar.Enable();
        acaoPausar.performed += OnTeclaPausaPressionada;
    }

    private void OnDisable()
    {
        acaoPausar.performed -= OnTeclaPausaPressionada;
        acaoPausar.Disable();
    }

    private void Start()
    {
        ResolverPlayerNaCena();
        CarregarPreferenciasSalvas();
        RetomarJogo();
    }

    /// <summary>
    /// Permite injetar dinamicamente o Player_Survivalist instanciado por um spawner.
    /// </summary>
    public void RegistrarPlayer(ThirdPersonController novoPlayer)
    {
        controladorPlayer = novoPlayer;
        CachearModulosDoPlayer();
        AplicarEstadoPausaNoPlayer(jogoPausado);
    }

    private void ResolverPlayerNaCena()
    {
        if (controladorPlayer == null)
        {
            controladorPlayer = FindFirstObjectByType<ThirdPersonController>();
        }

        CachearModulosDoPlayer();
    }

    private void CachearModulosDoPlayer()
    {
        if (controladorPlayer == null)
        {
            _starterInputs = null;
            _aimController = null;
            _perspectiveSwitcher = null;
            _purifierEmitter = null;
            return;
        }

        _starterInputs = controladorPlayer.GetComponent<StarterAssetsInputs>();
        _aimController = controladorPlayer.GetComponent<AimCameraController>();
        _perspectiveSwitcher = controladorPlayer.GetComponent<CameraPerspectiveSwitcher>();
        _purifierEmitter = controladorPlayer.GetComponent<PurifierEmitter>();
    }

    private void OnDestroy()
    {
        if (botaoContinuar != null) botaoContinuar.onClick.RemoveListener(RetomarJogo);
        if (botaoConfiguracoes != null) botaoConfiguracoes.onClick.RemoveListener(AbrirConfiguracoes);
        if (botaoMenuPrincipal != null) botaoMenuPrincipal.onClick.RemoveListener(VoltarAoMenuPrincipal);
        if (botaoVoltarConfig != null) botaoVoltarConfig.onClick.RemoveListener(FecharConfiguracoes);

        if (sliderVolume != null) sliderVolume.onValueChanged.RemoveListener(AlterarVolume);
        if (sliderSensibilidade != null) sliderSensibilidade.onValueChanged.RemoveListener(AlterarSensibilidade);
    }

    private void ConfigurarInputPausa()
    {
        if (acaoPausar == null || acaoPausar.bindings.Count == 0)
        {
            acaoPausar = new InputAction("Pausar", InputActionType.Button);
            acaoPausar.AddBinding("<Keyboard>/escape");
            acaoPausar.AddBinding("<Keyboard>/p");
        }
    }

    private void RegistrarEventosUI()
    {
        if (botaoContinuar != null) botaoContinuar.onClick.AddListener(RetomarJogo);
        if (botaoConfiguracoes != null) botaoConfiguracoes.onClick.AddListener(AbrirConfiguracoes);
        if (botaoMenuPrincipal != null) botaoMenuPrincipal.onClick.AddListener(VoltarAoMenuPrincipal);
        if (botaoVoltarConfig != null) botaoVoltarConfig.onClick.AddListener(FecharConfiguracoes);

        if (sliderVolume != null) sliderVolume.onValueChanged.AddListener(AlterarVolume);
        if (sliderSensibilidade != null) sliderSensibilidade.onValueChanged.AddListener(AlterarSensibilidade);
    }

    private void CarregarPreferenciasSalvas()
    {
        GameSettings.GarantirCarregado();

        if (sliderVolume != null)
        {
            sliderVolume.minValue = 0f;
            sliderVolume.maxValue = 1f;
            sliderVolume.SetValueWithoutNotify(GameSettings.VolumeGeral);
        }

        if (sliderSensibilidade != null)
        {
            sliderSensibilidade.minValue = GameSettings.SENSIBILIDADE_MIN;
            sliderSensibilidade.maxValue = GameSettings.SENSIBILIDADE_MAX;
            sliderSensibilidade.SetValueWithoutNotify(GameSettings.SensibilidadeMouse);
        }
    }

    private void OnTeclaPausaPressionada(InputAction.CallbackContext context)
    {
        if (jogoPausado && painelConfiguracoes != null && painelConfiguracoes.activeSelf)
        {
            FecharConfiguracoes();
            return;
        }

        if (jogoPausado)
            RetomarJogo();
        else
            PausarJogo();
    }

    public void PausarJogo()
    {
        if (controladorPlayer == null) ResolverPlayerNaCena();

        jogoPausado = true;
        Time.timeScale = 0f;

        AplicarEstadoPausaNoPlayer(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (painelPausa != null) painelPausa.SetActive(true);
        if (painelConfiguracoes != null) painelConfiguracoes.SetActive(false);
    }

    public void RetomarJogo()
    {
        if (controladorPlayer == null) ResolverPlayerNaCena();

        jogoPausado = false;
        Time.timeScale = 1f;

        if (painelPausa != null) painelPausa.SetActive(false);
        if (painelConfiguracoes != null) painelConfiguracoes.SetActive(false);

        AplicarEstadoPausaNoPlayer(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void AplicarEstadoPausaNoPlayer(bool pausado)
    {
        bool ativo = !pausado;

        if (_starterInputs != null)
        {
            _starterInputs.cursorLocked = ativo;
            _starterInputs.cursorInputForLook = ativo;

            if (pausado)
            {
                _starterInputs.move = Vector2.zero;
                _starterInputs.look = Vector2.zero;
                _starterInputs.jump = false;
                _starterInputs.sprint = false;
            }
        }

        if (controladorPlayer != null) controladorPlayer.enabled = ativo;
        if (_aimController != null) _aimController.enabled = ativo;
        if (_perspectiveSwitcher != null) _perspectiveSwitcher.enabled = ativo;
        if (_purifierEmitter != null) _purifierEmitter.enabled = ativo;
    }

    public void AbrirConfiguracoes()
    {
        if (painelPausa != null) painelPausa.SetActive(false);
        if (painelConfiguracoes != null) painelConfiguracoes.SetActive(true);
    }

    public void FecharConfiguracoes()
    {
        GameSettings.Salvar();
        if (painelConfiguracoes != null) painelConfiguracoes.SetActive(false);
        if (painelPausa != null) painelPausa.SetActive(true);
    }

    public void AlterarVolume(float novoVolume)
    {
        GameSettings.DefinirVolume(novoVolume);
    }

    public void AlterarSensibilidade(float novaSensibilidade)
    {
        GameSettings.DefinirSensibilidade(novaSensibilidade);
    }

    public void VoltarAoMenuPrincipal()
    {
        Time.timeScale = 1f;
        GameSettings.Salvar();

        if (string.IsNullOrWhiteSpace(nomeCenaMenuPrincipal))
        {
            Debug.LogError($"[{nameof(ControladorMenuPausa)}] Nome da cena do Menu Principal não definido!", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nomeCenaMenuPrincipal))
        {
            Debug.LogError($"[{nameof(ControladorMenuPausa)}] A cena '{nomeCenaMenuPrincipal}' não está no File → Build Profiles → Scene List!", this);
            return;
        }

        SceneManager.LoadScene(nomeCenaMenuPrincipal);
    }

    private void ValidarReferencias()
    {
        if (painelPausa == null || painelConfiguracoes == null)
            Debug.LogWarning($"[{nameof(ControladorMenuPausa)}] Arraste os painéis de Pausa e Configurações no Inspector.", this);
    }
}