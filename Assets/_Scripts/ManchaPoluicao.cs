// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using UnityEngine;

/// <summary>
/// Controla uma mancha de poluição (terrestre ou sobre o rio):
/// - Causa dano tóxico periódico enquanto um IDamageable permanecer sobre ela;
/// - É purificada e encolhida gradualmente via IPurifiable até ser eliminada;
/// - Dispara eventos estáticos para a HUD contar o progresso de limpeza automaticamente.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ManchaPoluicao : MonoBehaviour, IPurifiable
{
    public static event Action<ManchaPoluicao> OnManchaRegistrada;
    public static event Action<ManchaPoluicao> OnManchaEliminada;

    [Header("Purificação")]
    [Tooltip("Quantidade total de purificação necessária para eliminar esta mancha.")]
    [Min(0.1f)] [SerializeField] private float resistenciaPurificacao = 100f;

    [Tooltip("Tamanho mínimo proporcional antes de sumir completamente.")]
    [Range(0.05f, 0.5f)] [SerializeField] private float escalaMinimaAntesDeSumir = 0.12f;

    [Header("Dano Tóxico no Jogador")]
    [SerializeField] private float danoPorTick = 10f;
    [Min(0.1f)] [SerializeField] private float intervaloEntreTicks = 0.75f;
    [Tooltip("Mostra um aviso no Console enquanto o PlayerHealth (Etapa 2) ainda não existe.")]
    [SerializeField] private bool logDebugSemSistemaVida = true;

    [Header("Comportamento sobre o Rio")]
    [Tooltip("Marque apenas nas manchas colocadas sobre o Rio_Cerrado.")]
    [SerializeField] private bool flutuarNaAgua = false;
    [SerializeField] private float amplitudeFlutuacao = 0.05f;
    [SerializeField] private float velocidadeFlutuacao = 1.9f;

    private float _progressoAtual;
    private bool _eliminada;
    private Vector3 _escalaInicial;
    private Vector3 _posicaoInicial;
    private float _faseAleatoria;
    private float _proximoTickDano;

    public bool IsPurified => _eliminada;
    public float PurificationProgress => Mathf.Clamp01(_progressoAtual / Mathf.Max(resistenciaPurificacao, 0.01f));

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        _escalaInicial = transform.localScale;
        _posicaoInicial = transform.position;
        _faseAleatoria = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
    }

    private void OnEnable()
    {
        if (!_eliminada)
            OnManchaRegistrada?.Invoke(this);
    }

    private void Update()
    {
        if (_eliminada || !flutuarNaAgua)
            return;

        float deslocamentoY = Mathf.Sin(Time.time * velocidadeFlutuacao + _faseAleatoria) * amplitudeFlutuacao;
        transform.position = new Vector3(_posicaoInicial.x, _posicaoInicial.y + deslocamentoY, _posicaoInicial.z);
    }

    #region IPurifiable
    public void Purify(float amount, Vector3 hitPoint)
    {
        if (_eliminada || amount <= 0f)
            return;

        _progressoAtual = Mathf.Clamp(_progressoAtual + amount, 0f, resistenciaPurificacao);
        AtualizarFeedbackVisual();

        if (_progressoAtual >= resistenciaPurificacao)
        {
            EliminarMancha();
        }
    }
    #endregion

    private void AtualizarFeedbackVisual()
    {
        float fatorRestante = Mathf.Lerp(1f, escalaMinimaAntesDeSumir, PurificationProgress);
        transform.localScale = new Vector3(
            _escalaInicial.x * fatorRestante,
            _escalaInicial.y,
            _escalaInicial.z * fatorRestante
        );
    }

    private void EliminarMancha()
    {
        _eliminada = true;
        OnManchaEliminada?.Invoke(this);
        Destroy(gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        if (_eliminada || Time.time < _proximoTickDano)
            return;

        IDamageable alvo = other.GetComponentInParent<IDamageable>();
        if (alvo != null)
        {
            alvo.ReceberDano(danoPorTick, transform.position);
            _proximoTickDano = Time.time + intervaloEntreTicks;
            return;
        }

        // Validação temporária antes da Etapa 2 (confirma que o trigger está detectando o Survivalist)
        if (logDebugSemSistemaVida && other.GetComponentInParent<CharacterController>() != null)
        {
            Debug.Log($"[ManchaPoluicao] Jogador pisou na poluição '{name}' (-{danoPorTick} vida quando PlayerHealth estiver ativo).", this);
            _proximoTickDano = Time.time + intervaloEntreTicks;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<CharacterController>() != null)
        {
            _proximoTickDano = 0f;
        }
    }
}