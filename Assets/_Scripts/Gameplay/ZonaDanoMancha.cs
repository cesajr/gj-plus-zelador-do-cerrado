// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;

/// <summary>
/// Aplica dano periódico a qualquer alvo IDamageable (como PlayerHealth) que tocar
/// no Trigger da Mancha_Poluicao. Para imediatamente quando a mancha for purificada
/// ou quando o jogo estiver pausado.
/// Anexe ao Prefab Mancha_Poluicao (no mesmo GameObject do Collider Is Trigger).
/// </summary>
[RequireComponent(typeof(Collider))]
public class ZonaDanoMancha : MonoBehaviour
{
    [Header("Configuração do Dano Tóxico")]
    [Tooltip("Quantidade de vida removida a cada tick de contato com a mancha.")]
    [Min(1f)] [SerializeField] private float danoPorTick = 10f;

    [Tooltip("Tempo mínimo (em segundos) entre um dano e outro enquanto o jogador permanece na mancha.")]
    [Min(0.1f)] [SerializeField] private float intervaloEntreDanos = 0.8f;

    [Tooltip("Se marcado, aplica o primeiro dano instantaneamente ao encostar na mancha.")]
    [SerializeField] private bool aplicarDanoImediatoAoEntrar = true;

    [Header("Diagnóstico")]
    [SerializeField] private bool mostrarLogDeDano = false;

    private ManchaPoluicao _mancha;
    private Collider _collider;
    private float _proximoTempoDeDano;

    private void Awake()
    {
        _mancha = GetComponentInParent<ManchaPoluicao>();
        _collider = GetComponent<Collider>();

        ValidarColliderTrigger();
    }

    private void ValidarColliderTrigger()
    {
        if (_collider == null)
            return;

        if (_collider is MeshCollider meshCol && !meshCol.convex)
        {
            Debug.LogWarning(
                $"[{nameof(ZonaDanoMancha)}] '{name}' usa um MeshCollider não-convexo, que não suporta Is Trigger. " +
                "Troque por BoxCollider ou SphereCollider marcado como Is Trigger.",
                this
            );
            return;
        }

        if (!_collider.isTrigger)
        {
            _collider.isTrigger = true;
            Debug.LogWarning($"[{nameof(ZonaDanoMancha)}] 'Is Trigger' foi ativado automaticamente em '{name}'. Marque no Prefab para salvar.", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!aplicarDanoImediatoAoEntrar)
            return;

        TentarAplicarDano(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TentarAplicarDano(other);
    }

    private void TentarAplicarDano(Collider other)
    {
        if (Time.timeScale <= 0.01f)
            return;

        if (_mancha != null && _mancha.IsPurified)
            return;

        if (Time.time < _proximoTempoDeDano)
            return;

        IDamageable alvo = other.GetComponentInParent<IDamageable>();
        if (alvo == null)
            return;

        _proximoTempoDeDano = Time.time + intervaloEntreDanos;
        alvo.ReceberDano(danoPorTick, transform.position);

        if (mostrarLogDeDano)
        {
            Debug.Log($"[{nameof(ZonaDanoMancha)}] Aplicou {danoPorTick} de dano tóxico em '{other.transform.root.name}'.", this);
        }
    }
}
