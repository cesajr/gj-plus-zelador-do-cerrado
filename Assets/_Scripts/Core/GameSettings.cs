// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using UnityEngine;

/// <summary>
/// Centraliza e persiste volume e sensibilidade entre Menu Principal, Menu de Pausa e Gameplay.
/// Usa um multiplicador de sensibilidade (padrão 1.0x) aplicado sobre AimCameraController.
/// </summary>
public static class GameSettings
{
    public const string CHAVE_VOLUME = "Config_VolumeGeral";
    public const string CHAVE_SENSIBILIDADE = "Config_SensibilidadeMouse";

    public const float VOLUME_PADRAO = 1.0f;
    public const float SENSIBILIDADE_PADRAO = 1.0f;
    public const float SENSIBILIDADE_MIN = 0.2f;
    public const float SENSIBILIDADE_MAX = 2.5f;

    public static float VolumeGeral { get; private set; } = VOLUME_PADRAO;
    public static float SensibilidadeMouse { get; private set; } = SENSIBILIDADE_PADRAO;

    public static event Action OnConfiguracoesAlteradas;

    private static bool _carregado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InicializarAntesDaCena()
    {
        Carregar();
    }

    public static void Carregar()
    {
        VolumeGeral = Mathf.Clamp01(PlayerPrefs.GetFloat(CHAVE_VOLUME, VOLUME_PADRAO));
        SensibilidadeMouse = Mathf.Clamp(
            PlayerPrefs.GetFloat(CHAVE_SENSIBILIDADE, SENSIBILIDADE_PADRAO),
            SENSIBILIDADE_MIN,
            SENSIBILIDADE_MAX
        );

        AudioListener.volume = VolumeGeral;
        _carregado = true;
    }

    public static void GarantirCarregado()
    {
        if (!_carregado) Carregar();
    }

    public static void DefinirVolume(float novoVolume)
    {
        GarantirCarregado();
        VolumeGeral = Mathf.Clamp01(novoVolume);
        AudioListener.volume = VolumeGeral;
        PlayerPrefs.SetFloat(CHAVE_VOLUME, VolumeGeral);
        OnConfiguracoesAlteradas?.Invoke();
    }

    public static void DefinirSensibilidade(float novaSensibilidade)
    {
        GarantirCarregado();
        SensibilidadeMouse = Mathf.Clamp(novaSensibilidade, SENSIBILIDADE_MIN, SENSIBILIDADE_MAX);
        PlayerPrefs.SetFloat(CHAVE_SENSIBILIDADE, SensibilidadeMouse);
        OnConfiguracoesAlteradas?.Invoke();
    }

    public static void Salvar()
    {
        PlayerPrefs.Save();
    }
}
