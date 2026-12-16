// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;

/// <summary>
/// Contrato simples para qualquer entidade que possa receber dano (ex.: PlayerHealth).
/// Permite que manchas de poluição ou obstáculos causem dano sem acoplamento direto.
/// </summary>
public interface IDamageable
{
    void ReceberDano(float quantidade, Vector3 origemDano);
}
