// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Objeto coletável da Arma Purificadora no cenário.
/// Anima o modelo visual (rotação + flutuação) mantendo o Trigger fixo
/// e libera o PlayerPurifierUnlock quando o jogador se aproxima (ou aperta E).
/// </summary>
[RequireComponent(typeof(Collider))]
public class ColetavelPurificador : MonoBehaviour
{
    [Header("Interação")]
    [Tooltip("Desmarcado = pega automaticamente ao encostar. Marcado = exige apertar a tecla E.")]
    [SerializeField] private bool exigirTeclaE = false;
    [Min(0.5f)] [SerializeField] private float raioColeta = 3f;

    [Header("Animação de Destaque no Cenário")]
    [Tooltip("Arraste o filho Visual_Arma para girar/flutuar sem mover o Trigger.")]
    [SerializeField] private Transform visualParaAnimar;
    [SerializeField] private float velocidadeRotacao = 55f;
    [SerializeField] private float amplitudeFlutuacao = 0.18f;
    [SerializeField] private float velocidadeFlutuacao = 2.2f;

    [Header("Feedback Opcional")]
    [Tooltip("Sobrescreve o som padrão do PlayerPurifierUnlock, se atribuído.")]
    [SerializeField] private AudioClip somColetaOpcional;
    [Tooltip("Opcional: Prefab de partículas (burst) instanciado ao coletar.")]
    [SerializeField] private GameObject vfxColetaOpcional;

    private Vector3 _posicaoLocalInicialVisual;
    private PlayerPurifierUnlock _playerNoAlcance;
    private bool _coletado;

    public bool JogadorNoAlcance => !_coletado && _playerNoAlcance != null;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (TryGetComponent<SphereCollider>(out var esfera))
            esfera.radius = raioColeta / Mathf.Max(0.001f,
                Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z)));

        if (visualParaAnimar == null)
            visualParaAnimar = transform;

        _posicaoLocalInicialVisual = visualParaAnimar.localPosition;
    }

    private void Update()
    {
        if (_coletado || Time.timeScale <= 0f)
            return;

        AnimarVisual();

        if (exigirTeclaE && _playerNoAlcance != null && TeclaEPressionada())
        {
            ConcluirColeta(_playerNoAlcance);
        }
    }

    private void AnimarVisual()
    {
        if (visualParaAnimar == null)
            return;

        visualParaAnimar.Rotate(Vector3.up, velocidadeRotacao * Time.deltaTime, Space.World);

        float deslocamentoY = Mathf.Sin(Time.time * velocidadeFlutuacao) * amplitudeFlutuacao;
        visualParaAnimar.localPosition = _posicaoLocalInicialVisual + new Vector3(0f, deslocamentoY, 0f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_coletado)
            return;

        PlayerPurifierUnlock unlock = other.GetComponentInParent<PlayerPurifierUnlock>();
        if (unlock == null || unlock.PossuiPurificador)
            return;

        if (!exigirTeclaE)
        {
            ConcluirColeta(unlock);
        }
        else
        {
            _playerNoAlcance = unlock;
            Debug.Log("[ColetavelPurificador] Pressione [E] para pegar a Arma Purificadora.", this);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (_playerNoAlcance == null)
            return;

        PlayerPurifierUnlock unlock = other.GetComponentInParent<PlayerPurifierUnlock>();
        if (unlock == _playerNoAlcance)
            _playerNoAlcance = null;
    }

    private void ConcluirColeta(PlayerPurifierUnlock playerUnlock)
    {
        if (_coletado || !playerUnlock.DesbloquearPurificador(somColetaOpcional))
            return;

        _coletado = true;

        if (vfxColetaOpcional != null)
            Instantiate(vfxColetaOpcional, transform.position, Quaternion.identity);

        Destroy(gameObject);
    }

    private bool TeclaEPressionada()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.95f, 1f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, raioColeta);
    }
}
