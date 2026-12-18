// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using UnityEngine;

/// <summary>
/// Controla o estado bloqueado/desbloqueado da Arma Purificadora no Survivalist.
/// Mantém o PurifierEmitter e os visuais da arma desligados até a coleta no cenário
/// e notifica a HUD (Etapa 4) via eventos C#.
/// Anexe ao GameObject Player_Survivalist dentro da Prefab Variant PlayerSystem_Survivalist.
/// </summary>
public class PlayerPurifierUnlock : MonoBehaviour
{
    public static event Action OnPurificadorDesbloqueado;
    public event Action<bool> OnEstadoAlterado;

    [Header("Configuração Inicial")]
    [Tooltip("Deixe DESMARCADO na fase principal para o player precisar encontrar a arma.")]
    [SerializeField] private bool iniciarDesbloqueado = false;

    [Header("Componentes e Visuais Controlados")]
    [Tooltip("Arraste aqui o PurifierEmitter (e opcionalmente o AimCameraController).")]
    [SerializeField] private MonoBehaviour[] componentesParaLiberar;

    [Tooltip("Arraste aqui o modelo 3D da arma na mão, PurifierVFX e/ou Crosshair.")]
    [SerializeField] private GameObject[] objetosParaAtivar;

    [Header("Feedback Sonoro (Opcional)")]
    [Tooltip("Arraste o filho Audio_Player da Prefab Variant.")]
    [SerializeField] private AudioSource fonteAudio;
    [SerializeField] private AudioClip somColetaPadrao;
    [Range(0f, 1f)] [SerializeField] private float volumeColeta = 0.9f;

    public bool PossuiPurificador { get; private set; }

    private void Awake()
    {
        if (fonteAudio == null)
            fonteAudio = GetComponentInChildren<AudioSource>();

        PossuiPurificador = iniciarDesbloqueado;
        AplicarEstadoEquipamento(PossuiPurificador);
    }

    private void Start()
    {
        AtualizarSensibilidadeSemArma();
        OnEstadoAlterado?.Invoke(PossuiPurificador);
    }

    private void OnEnable()
    {
        GameSettings.OnConfiguracoesAlteradas += AtualizarSensibilidadeSemArma;
    }

    private void OnDisable()
    {
        GameSettings.OnConfiguracoesAlteradas -= AtualizarSensibilidadeSemArma;
    }

    private void AtualizarSensibilidadeSemArma()
    {
        // Após a coleta, AimCameraController aplica também o multiplicador da mira.
        if (PossuiPurificador) return;
        GameSettings.GarantirCarregado();
        var controlador = GetComponent<StarterAssets.ThirdPersonController>();
        if (controlador != null)
            controlador.Sensitivity = GameSettings.SensibilidadeMouse;
    }

    /// <summary>
    /// Chamado pelo ColetavelPurificador ao ser encontrado pelo jogador.
    /// Retorna true se o desbloqueio acabou de acontecer.
    /// </summary>
    public bool DesbloquearPurificador(AudioClip somCustomizado = null)
    {
        if (PossuiPurificador)
            return false;

        PossuiPurificador = true;
        AplicarEstadoEquipamento(true);

        AudioClip clipParaTocar = somCustomizado != null ? somCustomizado : somColetaPadrao;
        if (fonteAudio != null && clipParaTocar != null)
        {
            fonteAudio.pitch = 1f;
            fonteAudio.PlayOneShot(clipParaTocar, volumeColeta);
        }

        Debug.Log($"[{nameof(PlayerPurifierUnlock)}] Arma Purificadora adquirida! PurifierEmitter liberado.", this);

        OnEstadoAlterado?.Invoke(true);
        OnPurificadorDesbloqueado?.Invoke();
        return true;
    }

    private void AplicarEstadoEquipamento(bool ativo)
    {
        if (componentesParaLiberar != null)
        {
            for (int i = 0; i < componentesParaLiberar.Length; i++)
            {
                if (componentesParaLiberar[i] != null)
                    componentesParaLiberar[i].enabled = ativo;
            }
        }

        if (objetosParaAtivar != null)
        {
            for (int i = 0; i < objetosParaAtivar.Length; i++)
            {
                if (objetosParaAtivar[i] != null)
                    objetosParaAtivar[i].SetActive(ativo);
            }
        }
    }
}
