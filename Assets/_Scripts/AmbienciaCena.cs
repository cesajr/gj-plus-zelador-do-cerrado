// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;

/// <summary>
/// Garante entrada suave (fade-in) da ambiência global ao carregar a cena
/// e reduz discretamente o volume enquanto o jogo estiver pausado (Time.timeScale == 0).
/// Anexe ao GameObject Audio_Ambiencia em 001_Cerrado_Poluido.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbienciaCena : MonoBehaviour
{
    [Header("Mixagem e Transição")]
    [Range(0f, 1f)]
    [SerializeField] private float volumeAlvo = 0.30f;

    [Min(0f)]
    [SerializeField] private float duracaoFadeIn = 2f;

    [Header("Comportamento na Pausa")]
    [Tooltip("Reduz o volume da ambiência proporcionalmente quando o Menu de Pausa abre.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float multiplicadorNaPausa = 0.45f;

    [SerializeField] private float velocidadeTransicaoPausa = 6f;

    private AudioSource _audioSource;
    private float _tempoDecorridoFade;
    private float _fatorPausaAtual = 1f;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        _audioSource.loop = true;
        _audioSource.spatialBlend = 0f; // Garante modo 2D global
        _audioSource.volume = duracaoFadeIn > 0f ? 0f : volumeAlvo;
    }

    private void Start()
    {
        if (_audioSource.clip != null && !_audioSource.isPlaying)
            _audioSource.Play();
    }

    private void Update()
    {
        // Usa unscaledDeltaTime para o fade funcionar mesmo se o jogo pausar no início
        float dt = Time.unscaledDeltaTime;

        if (_tempoDecorridoFade < duracaoFadeIn)
            _tempoDecorridoFade = Mathf.Min(duracaoFadeIn, _tempoDecorridoFade + dt);

        float fatorFade = duracaoFadeIn > 0f ? (_tempoDecorridoFade / duracaoFadeIn) : 1f;

        bool pausado = Time.timeScale <= 0.01f;
        float alvoPausa = pausado ? multiplicadorNaPausa : 1f;
        _fatorPausaAtual = Mathf.MoveTowards(_fatorPausaAtual, alvoPausa, velocidadeTransicaoPausa * dt);

        _audioSource.volume = volumeAlvo * fatorFade * _fatorPausaAtual;
    }
}