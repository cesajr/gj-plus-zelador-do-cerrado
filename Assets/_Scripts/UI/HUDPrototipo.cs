// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Controla o HUD do protótipo de forma 100% orientada a eventos:
/// - Barra de vida com suavização, cor dinâmica e flash visual de dano/respawn (PlayerHealth);
/// - Contador exato de manchas restantes e total na cena (ManchaPoluicao);
/// - Objetivo dinâmico em 3 estágios: Coletar Arma -> Limpar Poluição -> Ir para a Fábrica.
/// Anexe ao HUD_PlayerCanvas.
/// </summary>
public class HUDPrototipo : MonoBehaviour
{
    [Header("Referências do Jogador (Opcional — busca automaticamente se vazio)")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerPurifierUnlock purifierUnlock;

    [Header("UI — Barra de Vida")]
    [Tooltip("Image com Image Type = Filled e Fill Method = Horizontal.")]
    [SerializeField] private Image barraVidaFill;
    [SerializeField] private TMP_Text textoVida;
    [SerializeField] private Color corVidaCheia = new Color(0.22f, 0.82f, 0.45f, 1f);
    [SerializeField] private Color corVidaMedia = new Color(0.95f, 0.78f, 0.20f, 1f);
    [SerializeField] private Color corVidaCritica = new Color(0.90f, 0.24f, 0.24f, 1f);
    [Min(1f)] [SerializeField] private float velocidadeSuavizacaoVida = 10f;

    [Header("UI — Feedback de Dano e Respawn (Opcional)")]
    [Tooltip("Image vermelha em tela cheia com Raycast Target DESMARCADO.")]
    [SerializeField] private Image overlayDano;
    [Range(0.05f, 0.6f)] [SerializeField] private float alphaMaximoFlashDano = 0.28f;
    [Min(0.5f)] [SerializeField] private float velocidadeFadeDano = 2.5f;
    [Tooltip("Texto ou painel exibido durante o tempo de respawn.")]
    [SerializeField] private GameObject avisoRespawn;

    [Header("UI — Contador de Poluição e Objetivo Dinâmico")]
    [SerializeField] private TMP_Text textoObjetivo;
    [SerializeField] private TMP_Text textoContadorManchas;
    [Tooltip("Opcional: barra de progresso de limpeza do Cerrado (Image Filled Horizontal).")]
    [SerializeField] private Image barraProgressoLimpezaOpcional;

    [Header("Textos dos 3 Estágios de Objetivo")]
    [SerializeField] private string objetivoBuscarArma = "Objetivo: Encontre a Arma Purificadora no Cerrado";
    [SerializeField] private string objetivoLimparPoluicao = "Objetivo: Elimine as manchas de poluição ({0} restantes)";
    [SerializeField] private string objetivoIrParaFabrica = "Objetivo: Cerrado limpo! Siga para a fábrica e resolva os puzzles";

    [Header("Evento de Conclusão da Limpeza")]
    [Tooltip("Dispara uma única vez quando todas as manchas da cena forem eliminadas (ex.: abrir portão/barreira da fábrica).")]
    [SerializeField] private UnityEvent onTodasManchasEliminadas;

    private readonly HashSet<ManchaPoluicao> _todasManchasConhecidas = new HashSet<ManchaPoluicao>();
    private readonly HashSet<ManchaPoluicao> _manchasRestantes = new HashSet<ManchaPoluicao>();

    private float _vidaFillAlvo = 1f;
    private float _vidaFillAtual = 1f;
    private float _alphaDanoAtual;
    private bool _possuiPurificador;
    private bool _todasManchasLimpasNotificado;

    private void Awake()
    {
        ResolverReferenciasJogador();

        if (avisoRespawn != null)
            avisoRespawn.SetActive(false);

        AplicarAlphaOverlayDano(0f);
    }

    private void OnEnable()
    {
        ResolverReferenciasJogador();
        InscreverEventos();
    }

    private void Start()
    {
        SincronizarEstadoInicial();
    }

    private void OnDisable()
    {
        DesinscreverEventos();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // Suaviza o preenchimento da barra de vida
        if (barraVidaFill != null && !Mathf.Approximately(_vidaFillAtual, _vidaFillAlvo))
        {
            _vidaFillAtual = Mathf.Lerp(_vidaFillAtual, _vidaFillAlvo, 1f - Mathf.Exp(-velocidadeSuavizacaoVida * dt));
            if (Mathf.Abs(_vidaFillAtual - _vidaFillAlvo) < 0.002f)
                _vidaFillAtual = _vidaFillAlvo;

            barraVidaFill.fillAmount = _vidaFillAtual;
            barraVidaFill.color = CalcularCorVida(_vidaFillAtual);
        }

        // Dissipa o flash vermelho de dano
        if (_alphaDanoAtual > 0f)
        {
            _alphaDanoAtual = Mathf.MoveTowards(_alphaDanoAtual, 0f, velocidadeFadeDano * dt);
            AplicarAlphaOverlayDano(_alphaDanoAtual);
        }
    }

    private void ResolverReferenciasJogador()
    {
        if (playerHealth == null)
        {
            playerHealth = GetComponentInParent<PlayerHealth>();
            if (playerHealth == null)
                playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        if (purifierUnlock == null)
        {
            purifierUnlock = GetComponentInParent<PlayerPurifierUnlock>();
            if (purifierUnlock == null)
                purifierUnlock = FindFirstObjectByType<PlayerPurifierUnlock>();
        }
    }

    private void InscreverEventos()
    {
        ManchaPoluicao.OnManchaRegistrada += HandleManchaRegistrada;
        ManchaPoluicao.OnManchaEliminada += HandleManchaEliminada;
        PlayerPurifierUnlock.OnPurificadorDesbloqueado += HandlePurificadorDesbloqueado;

        if (playerHealth != null)
        {
            playerHealth.OnVidaAlterada += HandleVidaAlterada;
            playerHealth.OnDanoRecebido += HandleDanoRecebido;
            playerHealth.OnMorreu += HandlePlayerMorreu;
            playerHealth.OnRespawnou += HandlePlayerRespawnou;
        }

        if (purifierUnlock != null)
        {
            purifierUnlock.OnEstadoAlterado += HandleEstadoPurificadorAlterado;
        }
    }

    private void DesinscreverEventos()
    {
        ManchaPoluicao.OnManchaRegistrada -= HandleManchaRegistrada;
        ManchaPoluicao.OnManchaEliminada -= HandleManchaEliminada;
        PlayerPurifierUnlock.OnPurificadorDesbloqueado -= HandlePurificadorDesbloqueado;

        if (playerHealth != null)
        {
            playerHealth.OnVidaAlterada -= HandleVidaAlterada;
            playerHealth.OnDanoRecebido -= HandleDanoRecebido;
            playerHealth.OnMorreu -= HandlePlayerMorreu;
            playerHealth.OnRespawnou -= HandlePlayerRespawnou;
        }

        if (purifierUnlock != null)
        {
            purifierUnlock.OnEstadoAlterado -= HandleEstadoPurificadorAlterado;
        }
    }

    private void SincronizarEstadoInicial()
    {
        // Varre as manchas já presentes na cena caso o OnEnable delas tenha rodado antes do HUD
        ManchaPoluicao[] manchasNaCena = FindObjectsByType<ManchaPoluicao>(FindObjectsSortMode.None);
        for (int i = 0; i < manchasNaCena.Length; i++)
        {
            RegistrarMancha(manchasNaCena[i]);
        }

        _possuiPurificador = purifierUnlock == null || purifierUnlock.PossuiPurificador;

        if (playerHealth != null)
        {
            _vidaFillAlvo = playerHealth.VidaNormalizada;
            _vidaFillAtual = _vidaFillAlvo;

            if (barraVidaFill != null)
            {
                barraVidaFill.fillAmount = _vidaFillAtual;
                barraVidaFill.color = CalcularCorVida(_vidaFillAtual);
            }

            AtualizarTextoVida(playerHealth.VidaAtual, playerHealth.VidaMaxima);
        }

        AtualizarUIPoluicaoEObjetivo();
    }

    private void RegistrarMancha(ManchaPoluicao mancha)
    {
        if (mancha == null || mancha.IsPurified)
            return;

        _todasManchasConhecidas.Add(mancha);
        _manchasRestantes.Add(mancha);
    }

    #region Handlers de Eventos
    private void HandleVidaAlterada(float atual, float maxima)
    {
        _vidaFillAlvo = Mathf.Clamp01(atual / Mathf.Max(maxima, 0.01f));
        AtualizarTextoVida(atual, maxima);
    }

    private void HandleDanoRecebido(float quantidade, Vector3 origem)
    {
        _alphaDanoAtual = alphaMaximoFlashDano;
        AplicarAlphaOverlayDano(_alphaDanoAtual);
    }

    private void HandlePlayerMorreu()
    {
        if (avisoRespawn != null)
            avisoRespawn.SetActive(true);
    }

    private void HandlePlayerRespawnou()
    {
        if (avisoRespawn != null)
            avisoRespawn.SetActive(false);

        _alphaDanoAtual = 0f;
        AplicarAlphaOverlayDano(0f);
    }

    private void HandleEstadoPurificadorAlterado(bool possui)
    {
        _possuiPurificador = possui;
        AtualizarUIPoluicaoEObjetivo();
    }

    private void HandlePurificadorDesbloqueado()
    {
        _possuiPurificador = true;
        AtualizarUIPoluicaoEObjetivo();
    }

    private void HandleManchaRegistrada(ManchaPoluicao mancha)
    {
        RegistrarMancha(mancha);
        AtualizarUIPoluicaoEObjetivo();
    }

    private void HandleManchaEliminada(ManchaPoluicao mancha)
    {
        if (mancha != null)
        {
            _todasManchasConhecidas.Add(mancha);
            _manchasRestantes.Remove(mancha);
        }

        AtualizarUIPoluicaoEObjetivo();

        if (!_todasManchasLimpasNotificado && _todasManchasConhecidas.Count > 0 && _manchasRestantes.Count == 0)
        {
            _todasManchasLimpasNotificado = true;
            Debug.Log("[HUDPrototipo] Todas as manchas de poluição foram eliminadas! Caminho para a fábrica liberado.", this);
            onTodasManchasEliminadas?.Invoke();
        }
    }
    #endregion

    private void AtualizarTextoVida(float atual, float maxima)
    {
        if (textoVida != null)
            textoVida.text = $"{Mathf.CeilToInt(atual)} / {Mathf.CeilToInt(maxima)}";
    }

    private void AtualizarUIPoluicaoEObjetivo()
    {
        int total = _todasManchasConhecidas.Count;
        int restantes = _manchasRestantes.Count;
        int limpas = Mathf.Max(0, total - restantes);

        if (textoContadorManchas != null)
        {
            if (total > 0)
                textoContadorManchas.text = $"Poluição restante: {restantes} / {total}";
            else
                textoContadorManchas.text = "Poluição restante: 0";
        }

        if (barraProgressoLimpezaOpcional != null)
        {
            barraProgressoLimpezaOpcional.fillAmount = total > 0 ? (float)limpas / total : 1f;
        }

        if (textoObjetivo != null)
        {
            if (!_possuiPurificador)
            {
                textoObjetivo.text = objetivoBuscarArma;
            }
            else if (total > 0 && restantes > 0)
            {
                textoObjetivo.text = string.Format(objetivoLimparPoluicao, restantes);
            }
            else
            {
                textoObjetivo.text = objetivoIrParaFabrica;
            }
        }
    }

    private Color CalcularCorVida(float normalizada)
    {
        if (normalizada >= 0.5f)
            return Color.Lerp(corVidaMedia, corVidaCheia, (normalizada - 0.5f) * 2f);

        return Color.Lerp(corVidaCritica, corVidaMedia, normalizada * 2f);
    }

    private void AplicarAlphaOverlayDano(float alpha)
    {
        if (overlayDano == null) return;

        Color cor = overlayDano.color;
        cor.a = alpha;
        overlayDano.color = cor;
    }
}
