// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;

/// <summary>
/// Banco de efeitos sonoros do jogador armazenado como ScriptableObject.
/// Mantém a Prefab Variant limpa: edite clipes e volumes aqui sem alterar o .prefab.
/// </summary>
[CreateAssetMenu(fileName = "SFX_Player_Cerraviva", menuName = "Cerraviva/Audio/Banco SFX Player")]
public class BancoSfxPlayer : ScriptableObject
{
    [Header("Passos por Superfície")]
    [Tooltip("Padrão usado sobre o Terrain do Cerrado.")]
    public AudioClip[] passosTerraCerrado;

    [Tooltip("Usado sobre pisos com Tag 'Concreto' ou 'Metal' (ex.: fábrica).")]
    public AudioClip[] passosConcretoFabrica;

    [Tooltip("Usado quando o jogador entra na zona do AguaRio ou pisa na layer Water.")]
    public AudioClip[] passosAgua;

    [Header("Pulo e Pouso")]
    public AudioClip[] sonsPulo;
    public AudioClip[] sonsPouso;

    [Header("Variação Natural (Evita Som Robótico)")]
    [Range(0.7f, 1f)] public float pitchMinimo = 0.92f;
    [Range(1f, 1.3f)] public float pitchMaximo = 1.08f;

    [Range(0f, 1f)] public float volumePassoAndando = 0.55f;
    [Range(0f, 1f)] public float volumePassoCorrendo = 0.85f;
    [Range(0f, 1f)] public float volumePulo = 0.7f;
    [Range(0f, 1f)] public float volumePousoMaximo = 0.9f;
}
