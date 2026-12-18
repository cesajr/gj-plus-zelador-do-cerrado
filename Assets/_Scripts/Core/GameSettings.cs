// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using UnityEngine;

/// <summary>
/// Centraliza e persiste volume e sensibilidade entre Menu Principal, Menu de Pausa e Gameplay.
/// Usa um multiplicador de sensibilidade (padrão 2.0x) aplicado sobre AimCameraController.
/// </summary>
public static class GameSettings
{
    public const string CHAVE_VOLUME = "Config_VolumeGeral";
    public const string CHAVE_SENSIBILIDADE = "Config_SensibilidadeMouse";
    private const string CHAVE_AJUSTE_SENSIBILIDADE_JAM = "Config_SensibilidadeJamV3";

    public const float VOLUME_PADRAO = 1.0f;
    public const float SENSIBILIDADE_PADRAO = 2.0f;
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
        // Migra uma vez o valor baixo das versões anteriores. Ajustes posteriores são preservados.
        if (PlayerPrefs.GetInt(CHAVE_AJUSTE_SENSIBILIDADE_JAM, 0) == 0)
        {
            float anterior = PlayerPrefs.GetFloat(CHAVE_SENSIBILIDADE, SENSIBILIDADE_PADRAO);
            PlayerPrefs.SetFloat(CHAVE_SENSIBILIDADE, Mathf.Max(anterior, SENSIBILIDADE_PADRAO));
            PlayerPrefs.SetInt(CHAVE_AJUSTE_SENSIBILIDADE_JAM, 1);
            PlayerPrefs.Save();
        }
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

    public static void ConfigurarSliderSensibilidade(UnityEngine.UI.Slider slider)
    {
        GarantirCarregado();
        // Alterar minValue/maxValue também emite onValueChanged. Suspenda todos
        // os listeners (inclusive de outros componentes) até restaurar o valor salvo.
        var eventos = slider.onValueChanged;
        slider.onValueChanged = new UnityEngine.UI.Slider.SliderEvent();
        try
        {
            slider.wholeNumbers = false;
            slider.minValue = SENSIBILIDADE_MIN;
            slider.maxValue = SENSIBILIDADE_MAX;
            slider.SetValueWithoutNotify(SensibilidadeMouse);
        }
        finally
        {
            slider.onValueChanged = eventos;
        }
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
