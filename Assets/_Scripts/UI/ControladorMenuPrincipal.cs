// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ControladorMenuPrincipal : MonoBehaviour
{
    [Header("Navegação de Cenas")]
    [Tooltip("Nome exato da cena do jogo registrada no Build Profiles.")]
    [SerializeField] private string nomeCenaJogo = "001_Cerrado_Poluido";

    [Header("Painéis da Interface")]
    [SerializeField] private GameObject painelPrincipal;
    [SerializeField] private GameObject painelConfiguracoes;

    [Header("Botões Principais")]
    [SerializeField] private Button botaoJogar;
    [SerializeField] private Button botaoConfiguracoes;
    [SerializeField] private Button botaoSair;
    [SerializeField] private Button botaoVoltarConfig;

    [Header("Controles de Configuração")]
    [SerializeField] private Slider sliderVolume;
    [SerializeField] private Slider sliderSensibilidade;

    private void Awake()
    {
        ValidarReferencias();
        GarantirEstadoInicial();
        RegistrarEventosUI();
    }

    private void Start()
    {
        CarregarPreferenciasSalvas();
    }

    private void OnDestroy()
    {
        if (botaoJogar != null) botaoJogar.onClick.RemoveListener(IniciarJogo);
        if (botaoConfiguracoes != null) botaoConfiguracoes.onClick.RemoveListener(AbrirConfiguracoes);
        if (botaoSair != null) botaoSair.onClick.RemoveListener(SairDoJogo);
        if (botaoVoltarConfig != null) botaoVoltarConfig.onClick.RemoveListener(FecharConfiguracoes);

        if (sliderVolume != null) sliderVolume.onValueChanged.RemoveListener(AlterarVolume);
        if (sliderSensibilidade != null) sliderSensibilidade.onValueChanged.RemoveListener(AlterarSensibilidade);
    }

    private void GarantirEstadoInicial()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (painelPrincipal != null) painelPrincipal.SetActive(true);
        if (painelConfiguracoes != null) painelConfiguracoes.SetActive(false);
    }

    private void RegistrarEventosUI()
    {
        if (botaoJogar != null) botaoJogar.onClick.AddListener(IniciarJogo);
        if (botaoConfiguracoes != null) botaoConfiguracoes.onClick.AddListener(AbrirConfiguracoes);
        if (botaoSair != null) botaoSair.onClick.AddListener(SairDoJogo);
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

    public void IniciarJogo()
    {
        GameSettings.Salvar();

        if (string.IsNullOrWhiteSpace(nomeCenaJogo))
        {
            Debug.LogError($"[{nameof(ControladorMenuPrincipal)}] Nome da cena do jogo não definido!", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nomeCenaJogo))
        {
            Debug.LogError($"[{nameof(ControladorMenuPrincipal)}] A cena '{nomeCenaJogo}' não está no File → Build Profiles → Scene List!", this);
            return;
        }

        SceneManager.LoadScene(nomeCenaJogo);
    }

    public void AbrirConfiguracoes()
    {
        if (painelPrincipal != null) painelPrincipal.SetActive(false);
        if (painelConfiguracoes != null) painelConfiguracoes.SetActive(true);
    }

    public void FecharConfiguracoes()
    {
        GameSettings.Salvar();
        if (painelConfiguracoes != null) painelConfiguracoes.SetActive(false);
        if (painelPrincipal != null) painelPrincipal.SetActive(true);
    }

    public void AlterarVolume(float novoVolume)
    {
        GameSettings.DefinirVolume(novoVolume);
    }

    public void AlterarSensibilidade(float novaSensibilidade)
    {
        GameSettings.DefinirSensibilidade(novaSensibilidade);
    }

    public void SairDoJogo()
    {
        GameSettings.Salvar();
        Debug.Log("[CERRAVIVA] Encerrando aplicação...");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ValidarReferencias()
    {
        if (painelPrincipal == null || painelConfiguracoes == null)
            Debug.LogWarning($"[{nameof(ControladorMenuPrincipal)}] Atribua os painéis Principal e Configurações no Inspector.", this);
    }
}