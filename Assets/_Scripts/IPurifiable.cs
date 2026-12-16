using UnityEngine;

/// <summary>
/// Interface implementada por qualquer objeto do cenário que pode ser restaurado pelo jato purificador.
/// </summary>
public interface IPurifiable
{
    /// <summary>Progresso normalizado de 0 (totalmente poluído) até 1 (totalmente purificado).</summary>
    float PurificationProgress { get; }

    /// <summary>Verdadeiro quando a purificação foi concluída.</summary>
    bool IsPurified { get; }

    /// <summary>Aplica uma quantidade de purificação no ponto atingido pelo jato.</summary>
    void Purify(float amount, Vector3 hitPoint);
}