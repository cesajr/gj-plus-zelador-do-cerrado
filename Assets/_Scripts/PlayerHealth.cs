// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

/// <summary>
/// Sistema de vida do Survivalist (implementa IDamageable):
/// - Recebe dano tóxico das manchas de poluição com janela curta de invulnerabilidade;
/// - Exibe feedback visual (flash vermelho via MaterialPropertyBlock) e áudio opcional;
/// - Executa respawn seguro com CharacterController e expõe eventos C# prontos para a HUD.
/// Anexe ao GameObject Player_Survivalist dentro da Prefab Variant PlayerSystem_Survivalist.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerHealth : MonoBehaviour, IDamageable
{
    public event Action<float, float> OnVidaAlterada;
    public event Action<float, Vector3> OnDanoRecebido;
    public event Action OnMorreu;
    public event Action OnRespawnou;

    [Header("Vida e Proteção")]
    [Min(1f)] [SerializeField] private float vidaMaxima = 100f;
    [Tooltip("Evita dano multiplicado instantâneo se o player pisar em 2 manchas sobrepostas.")]
    [Min(0f)] [SerializeField] private float tempoInvulnerabilidade = 0.35f;

    [Header("Estado Atual (Visualização no Inspector)")]
    [SerializeField] private float vidaAtual;

    [Header("Respawn")]
    [Tooltip("Opcional na cena. Se vazio, usa automaticamente o ponto onde o player nasceu.")]
    [SerializeField] private Transform pontoRespawnOpcional;
    [Min(0.2f)] [SerializeField] private float tempoAteRespawn = 1.5f;

    [Header("Regeneração Fora de Perigo (Opcional)")]
    [SerializeField] private bool regenerarForaDePerigo = false;
    [Min(1f)] [SerializeField] private float delayAntesRegenerar = 5f;
    [Min(0.5f)] [SerializeField] private float regeneracaoPorSegundo = 8f;

    [Header("Feedback Visual de Dano (URP)")]
    [SerializeField] private bool ativarFlashVisualDano = true;
    [SerializeField] private Color corFlashDano = new Color(1f, 0.28f, 0.28f, 1f);
    [Min(0.05f)] [SerializeField] private float duracaoFlashDano = 0.16f;

    [Header("Áudio de Dano e Morte (Opcional)")]
    [Tooltip("Arraste o filho Audio_Player da Prefab Variant.")]
    [SerializeField] private AudioSource fonteAudio;
    [SerializeField] private AudioClip somDano;
    [SerializeField] private AudioClip somMorte;
    [SerializeField] private AudioClip somRespawn;
    [Range(0f, 1f)] [SerializeField] private float volumeSfx = 0.85f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private CharacterController _characterController;
    private ThirdPersonController _thirdPersonController;
    private readonly List<Renderer> _renderersPersonagem = new List<Renderer>();
    private MaterialPropertyBlock _propBlockFlash;

    private Vector3 _posicaoRespawn;
    private Quaternion _rotacaoRespawn;

    private bool _estaMorto;
    private float _tempoFimInvulnerabilidade;
    private float _tempoUltimoDano = float.NegativeInfinity;
    private Coroutine _rotinaFlash;

    public float VidaAtual => vidaAtual;
    public float VidaMaxima => vidaMaxima;
    public float VidaNormalizada => Mathf.Clamp01(vidaAtual / Mathf.Max(vidaMaxima, 0.01f));
    public bool EstaMorto => _estaMorto;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _thirdPersonController = GetComponent<ThirdPersonController>();

        if (fonteAudio == null)
            fonteAudio = GetComponentInChildren<AudioSource>();

        ColetarRenderersDoPersonagem();
        _propBlockFlash = new MaterialPropertyBlock();

        vidaAtual = vidaMaxima;
    }

    private void Start()
    {
        if (pontoRespawnOpcional != null)
            DefinirPontoRespawn(pontoRespawnOpcional.position, pontoRespawnOpcional.rotation);
        else
            DefinirPontoRespawn(transform.position, transform.rotation);

        NotificarVidaAlterada();
    }

    private void Update()
    {
        if (_estaMorto || !regenerarForaDePerigo)
            return;

        if (vidaAtual < vidaMaxima && Time.time >= _tempoUltimoDano + delayAntesRegenerar)
        {
            Curar(regeneracaoPorSegundo * Time.deltaTime);
        }
    }

    private void OnDisable()
    {
        LimparFlashVisual();
    }

    #region IDamageable
    public void ReceberDano(float quantidade, Vector3 origemDano)
    {
        if (_estaMorto || quantidade <= 0f || Time.time < _tempoFimInvulnerabilidade)
            return;

        _tempoUltimoDano = Time.time;
        _tempoFimInvulnerabilidade = Time.time + tempoInvulnerabilidade;

        vidaAtual = Mathf.Max(0f, vidaAtual - quantidade);
        NotificarVidaAlterada();
        OnDanoRecebido?.Invoke(quantidade, origemDano);

        if (ativarFlashVisualDano)
            DispararFlashVisual();

        if (vidaAtual <= 0f)
        {
            IniciarMorte();
        }
        else
        {
            TocarSfx(somDano, variarPitch: true);
        }
    }
    #endregion

    public void Curar(float quantidade)
    {
        if (_estaMorto || quantidade <= 0f || vidaAtual >= vidaMaxima)
            return;

        vidaAtual = Mathf.Min(vidaMaxima, vidaAtual + quantidade);
        NotificarVidaAlterada();
    }

    /// <summary>
    /// Permite que futuros checkpoints atualizem o local de retorno do Survivalist.
    /// </summary>
    public void DefinirPontoRespawn(Vector3 novaPosicao, Quaternion novaRotacao)
    {
        _posicaoRespawn = novaPosicao;
        _rotacaoRespawn = novaRotacao;
    }

    private void IniciarMorte()
    {
        _estaMorto = true;
        TocarSfx(somMorte, variarPitch: false);
        OnMorreu?.Invoke();

        Debug.Log($"[{nameof(PlayerHealth)}] Survivalist neutralizado pela poluição. Respawn em {tempoAteRespawn:0.0}s...", this);
        StartCoroutine(RotinaRespawn());
    }

    private IEnumerator RotinaRespawn()
    {
        if (_thirdPersonController != null)
            _thirdPersonController.enabled = false;

        yield return new WaitForSeconds(tempoAteRespawn);

        LimparFlashVisual();

        // Obrigatório desativar o CharacterController antes de teletransportar na Unity
        _characterController.enabled = false;
        transform.SetPositionAndRotation(_posicaoRespawn, _rotacaoRespawn);
        Physics.SyncTransforms();
        _characterController.enabled = true;

        if (_thirdPersonController != null)
            _thirdPersonController.enabled = true;

        vidaAtual = vidaMaxima;
        _estaMorto = false;
        _tempoFimInvulnerabilidade = Time.time + 1f; // 1s de proteção pós-respawn

        NotificarVidaAlterada();
        TocarSfx(somRespawn, variarPitch: false);
        OnRespawnou?.Invoke();
    }

    private void ColetarRenderersDoPersonagem()
    {
        _renderersPersonagem.Clear();

        // Filtra apenas malhas do personagem para não tingir partículas (ex.: PurifierVFX)
        Renderer[] todos = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < todos.Length; i++)
        {
            if (todos[i] is MeshRenderer || todos[i] is SkinnedMeshRenderer)
            {
                _renderersPersonagem.Add(todos[i]);
            }
        }
    }

    private void DispararFlashVisual()
    {
        if (_renderersPersonagem.Count == 0)
            return;

        if (_rotinaFlash != null)
            StopCoroutine(_rotinaFlash);

        _rotinaFlash = StartCoroutine(RotinaFlashVisual());
    }

    private IEnumerator RotinaFlashVisual()
    {
        AplicarCorFlash(corFlashDano);
        yield return new WaitForSeconds(duracaoFlashDano);
        LimparFlashVisual();
        _rotinaFlash = null;
    }

    private void AplicarCorFlash(Color cor)
    {
        for (int i = 0; i < _renderersPersonagem.Count; i++)
        {
            Renderer r = _renderersPersonagem[i];
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(BaseColorId))
                continue;

            r.GetPropertyBlock(_propBlockFlash);
            _propBlockFlash.SetColor(BaseColorId, cor);
            r.SetPropertyBlock(_propBlockFlash);
        }
    }

    private void LimparFlashVisual()
    {
        for (int i = 0; i < _renderersPersonagem.Count; i++)
        {
            if (_renderersPersonagem[i] != null)
                _renderersPersonagem[i].SetPropertyBlock(null);
        }
    }

    private void TocarSfx(AudioClip clip, bool variarPitch)
    {
        if (fonteAudio == null || clip == null)
            return;

        fonteAudio.pitch = variarPitch ? UnityEngine.Random.Range(0.92f, 1.08f) : 1f;
        fonteAudio.PlayOneShot(clip, volumeSfx);
    }

    private void NotificarVidaAlterada()
    {
        OnVidaAlterada?.Invoke(vidaAtual, vidaMaxima);
    }
}
