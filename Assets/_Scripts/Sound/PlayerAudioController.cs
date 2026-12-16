// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using StarterAssets;
using UnityEngine;

/// <summary>
/// Controla SFX de passos, pulo e pouso do Survivalist com variação de pitch,
/// anti-repetição e detecção de superfície (Terra/Cerrado, Concreto/Fábrica e Água).
/// Anexe ao GameObject Player_Survivalist dentro da Prefab Variant PlayerSystem_Survivalist.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerAudioController : MonoBehaviour
{
    private enum TipoSuperficie { TerraCerrado, ConcretoFabrica, Agua }

    [Header("Referências")]
    [SerializeField] private BancoSfxPlayer bancoAudio;

    [Tooltip("Arraste o filho Audio_Player com AudioSource dedicado.")]
    [SerializeField] private AudioSource fonteAudioPassos;

    [Header("Ritmo das Passadas")]
    [Tooltip("Metros percorridos para cada passo andando.")]
    [SerializeField] private float distanciaPassoAndando = 1.75f;

    [Tooltip("Metros percorridos para cada passo correndo (passada mais longa).")]
    [SerializeField] private float distanciaPassoCorrendo = 2.35f;

    [Tooltip("Velocidade horizontal mínima (m/s) para contar deslocamento.")]
    [SerializeField] private float velocidadeMinimaPasso = 0.4f;

    [Header("Detecção de Pulo e Pouso")]
    [Tooltip("Tempo mínimo no ar (s) para tocar som de pouso — evita disparos falsos em ladeiras.")]
    [SerializeField] private float tempoMinimoArParaPouso = 0.18f;

    [Tooltip("Velocidade vertical positiva mínima (m/s) para diferenciar pulo de degrau.")]
    [SerializeField] private float velocidadeMinimaPulo = 1.5f;

    [Tooltip("Velocidade de queda (m/s) onde o som de pouso atinge volume máximo.")]
    [SerializeField] private float velocidadeQuedaMaxima = 12f;

    [Header("Detecção de Superfície")]
    [SerializeField] private LayerMask camadasChao = ~0;
    [SerializeField] private float alcanceRaycastChao = 0.6f;

    private CharacterController _controller;
    private ThirdPersonController _thirdPersonController;

    private Vector3 _ultimaPosicaoHorizontal;
    private float _distanciaAcumulada;
    private bool _estavaNoChao = true;
    private float _tempoNoAr;
    private float _picoVelocidadeQueda;
    private bool _estaNaAgua;
    private int _ultimoIndicePasso = -1;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _thirdPersonController = GetComponent<ThirdPersonController>();

        if (fonteAudioPassos == null)
        {
            fonteAudioPassos = GetComponentInChildren<AudioSource>();
        }

        _ultimaPosicaoHorizontal = new Vector3(transform.position.x, 0f, transform.position.z);
    }

    private void Update()
    {
        if (bancoAudio == null || fonteAudioPassos == null || Time.deltaTime <= 0f)
            return;

        bool noChao = _controller.isGrounded;
        float velVertical = _controller.velocity.y;

        AtualizarPuloEPouso(noChao, velVertical);
        AtualizarPassos(noChao);

        _estavaNoChao = noChao;
    }

    /// <summary>
    /// Chamado pelo AguaRio.cs ao entrar/sair da água para trocar passos para splash.
    /// </summary>
    public void DefinirNaAgua(bool naAgua)
    {
        _estaNaAgua = naAgua;
    }

    private void AtualizarPuloEPouso(bool noChao, float velVertical)
    {
        // Transição: saiu do chão
        if (_estavaNoChao && !noChao)
        {
            _tempoNoAr = 0f;
            _picoVelocidadeQueda = 0f;

            if (velVertical > velocidadeMinimaPulo)
            {
                TocarClipeAleatorio(bancoAudio.sonsPulo, bancoAudio.volumePulo, evitarRepeticao: false);
            }
        }
        // No ar: acumula tempo e maior velocidade de queda
        else if (!noChao)
        {
            _tempoNoAr += Time.deltaTime;
            if (velVertical < 0f)
            {
                _picoVelocidadeQueda = Mathf.Max(_picoVelocidadeQueda, -velVertical);
            }
        }
        // Transição: tocou o chão após queda real
        else if (!_estavaNoChao && noChao)
        {
            if (_tempoNoAr >= tempoMinimoArParaPouso)
            {
                float fatorImpacto = Mathf.Clamp01(_picoVelocidadeQueda / Mathf.Max(velocidadeQuedaMaxima, 1f));
                float volume = Mathf.Lerp(bancoAudio.volumePousoMaximo * 0.35f, bancoAudio.volumePousoMaximo, fatorImpacto);

                TocarClipeAleatorio(bancoAudio.sonsPouso, volume, evitarRepeticao: false);
                _distanciaAcumulada = 0f; // Evita passo instantâneo no mesmo frame do pouso
            }
        }
    }

    private void AtualizarPassos(bool noChao)
    {
        Vector3 posAtualXZ = new Vector3(transform.position.x, 0f, transform.position.z);
        float deltaDist = Vector3.Distance(posAtualXZ, _ultimaPosicaoHorizontal);
        _ultimaPosicaoHorizontal = posAtualXZ;

        if (!noChao)
            return;

        float velocidadeHorizontal = deltaDist / Time.deltaTime;
        if (velocidadeHorizontal < velocidadeMinimaPasso)
        {
            // Mantém parte da passada carregada para responder rápido ao voltar a andar
            _distanciaAcumulada = Mathf.Min(_distanciaAcumulada, distanciaPassoAndando * 0.5f);
            return;
        }

        bool correndo = _thirdPersonController != null &&
                        velocidadeHorizontal > (_thirdPersonController.MoveSpeed + 0.5f);

        float metaPasso = correndo ? distanciaPassoCorrendo : distanciaPassoAndando;
        _distanciaAcumulada += deltaDist;

        if (_distanciaAcumulada >= metaPasso)
        {
            _distanciaAcumulada -= metaPasso;
            float volume = correndo ? bancoAudio.volumePassoCorrendo : bancoAudio.volumePassoAndando;
            TocarPassoPorSuperficie(volume);
        }
    }

    private void TocarPassoPorSuperficie(float volume)
    {
        TipoSuperficie superficie = DetectarSuperficie();
        AudioClip[] clipes = superficie switch
        {
            TipoSuperficie.Agua => bancoAudio.passosAgua,
            TipoSuperficie.ConcretoFabrica => bancoAudio.passosConcretoFabrica,
            _ => bancoAudio.passosTerraCerrado
        };

        // Fallback seguro: se uma superfície ainda não tiver clipes, toca o padrão de terra
        if (clipes == null || clipes.Length == 0)
            clipes = bancoAudio.passosTerraCerrado;

        TocarClipeAleatorio(clipes, volume, evitarRepeticao: true);
    }

    private TipoSuperficie DetectarSuperficie()
    {
        if (_estaNaAgua)
            return TipoSuperficie.Agua;

        Vector3 origem = transform.position + Vector3.up * 0.25f;
        if (Physics.Raycast(origem, Vector3.down, out RaycastHit hit, alcanceRaycastChao, camadasChao, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.gameObject.layer == LayerMask.NameToLayer("Water"))
                return TipoSuperficie.Agua;

            if (hit.collider.CompareTag("Concreto") || hit.collider.CompareTag("Metal"))
                return TipoSuperficie.ConcretoFabrica;
        }

        return TipoSuperficie.TerraCerrado;
    }

    private void TocarClipeAleatorio(AudioClip[] clipes, float volume, bool evitarRepeticao)
    {
        if (clipes == null || clipes.Length == 0)
            return;

        int indice;
        if (evitarRepeticao && clipes.Length > 1)
        {
            do
            {
                indice = Random.Range(0, clipes.Length);
            } while (indice == _ultimoIndicePasso);

            _ultimoIndicePasso = indice;
        }
        else
        {
            indice = Random.Range(0, clipes.Length);
        }

        AudioClip escolhido = clipes[indice];
        if (escolhido == null)
            return;

        fonteAudioPassos.pitch = Random.Range(bancoAudio.pitchMinimo, bancoAudio.pitchMaximo);
        fonteAudioPassos.PlayOneShot(escolhido, volume);
    }
}