// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;

/// <summary>
/// Garante via código que o PurifierVFX e todos os seus ParticleSystems filhos
/// emitam em loop contínuo enquanto disparados, sem precisar configurar cada filho na Hierarchy.
/// Anexe apenas ao objeto pai PurifierVFX dentro da Prefab Variant PlayerSystem_Survivalist.
/// </summary>
public class PurifierVFXAutoLoop : MonoBehaviour
{
    [Header("Configuração Automática de Loop")]
    [Tooltip("Taxa mínima aplicada automaticamente se algum filho estiver com Rate over Time zerado.")]
    [Min(1f)] [SerializeField] private float taxaEmissaoMinimaFallback = 80f;

    [Tooltip("Garante capacidade mínima de partículas para o jato não pausar no meio do disparo.")]
    [Min(100)] [SerializeField] private int maxParticulasMinimo = 500;

    [Tooltip("Força Simulation Space = World para o jato deixar rastro natural ao mover a mira.")]
    [SerializeField] private bool forcarEspacoWorld = true;

    private void Awake()
    {
        ConfigurarHierarquiaParticulas();
    }

    [ContextMenu("Aplicar Configuração Agora")]
    public void ConfigurarHierarquiaParticulas()
    {
        ParticleSystem[] sistemas = GetComponentsInChildren<ParticleSystem>(true);

        if (sistemas.Length == 0)
        {
            Debug.LogWarning($"[{nameof(PurifierVFXAutoLoop)}] Nenhum ParticleSystem encontrado em '{name}'. Se estiver usando VFX Graph (VisualEffect), ajuste o bloco Spawn direto no grafo.", this);
            return;
        }

        for (int i = 0; i < sistemas.Length; i++)
        {
            ParticleSystem ps = sistemas[i];

            // Para antes de configurar para evitar burst indesejado ao iniciar a cena
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.stopAction = ParticleSystemStopAction.None;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = Mathf.Max(main.maxParticles, maxParticulasMinimo);

            if (forcarEspacoWorld)
                main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;

            // Se o emissor dependia só de Burst ou Rate over Distance, ativa fluxo contínuo por tempo
            if (emission.rateOverTimeMultiplier <= 0.01f)
            {
                emission.rateOverTime = new ParticleSystem.MinMaxCurve(taxaEmissaoMinimaFallback);
            }
        }
    }
}