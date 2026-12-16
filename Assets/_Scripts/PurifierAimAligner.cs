// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;

/// <summary>
/// Alinha continuamente o Ponto_Disparo, o PurifierVFX e (opcionalmente) o modelo 3D da arma
/// à direção exata em que a câmera do jogador está olhando (cima, baixo e laterais),
/// corrigindo a paralaxe de 3ª pessoa sem depender de animações ou rig.
/// Anexe ao Player_Survivalist dentro da Prefab Variant PlayerSystem_Survivalist.
/// </summary>
[DefaultExecutionOrder(50)]
public class PurifierAimAligner : MonoBehaviour
{
    [Header("Referências")]
    [Tooltip("Arraste o Ponto_Disparo (mesmo Transform usado no Tps Nozzle do PurifierEmitter).")]
    [SerializeField] private Transform pontoDisparo;

    [Tooltip("Opcional: arraste o PurifierVFX caso ele não seja filho direto de Ponto_Disparo.")]
    [SerializeField] private Transform purifierVFXOpcional;

    [Tooltip("Opcional: arraste Arma_Purificadora se quiser que o modelo 3D também incline para cima/baixo.")]
    [SerializeField] private Transform armaVisualOpcional;

    [Header("Mira e Convergência (3ª Pessoa)")]
    [Min(2f)] [SerializeField] private float alcanceMaximoMira = 25f;
    [Tooltip("Evita que a arma vire para trás caso algum objeto passe colado na lente da câmera.")]
    [Min(0.5f)] [SerializeField] private float distanciaMinimaConvergencia = 2.2f;
    [Tooltip("Velocidade de rotação suave (valores maiores = resposta instantânea).")]
    [Min(1f)] [SerializeField] private float velocidadeAlinhamento = 25f;

    [Header("Limites Verticais (Pitch)")]
    [Range(-85f, 0f)] [SerializeField] private float anguloMinimoBaixo = -70f;
    [Range(0f, 85f)] [SerializeField] private float anguloMaximoCima = 65f;

    private readonly RaycastHit[] _bufferImpactos = new RaycastHit[16];
    private Camera _cameraPrincipal;
    private Quaternion _rotacaoLocalInicialArma = Quaternion.identity;
    private Vector3 _ultimoPontoMira;

    private void Awake()
    {
        if (armaVisualOpcional != null)
            _rotacaoLocalInicialArma = armaVisualOpcional.localRotation;
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0.01f)
            return;

        if (_cameraPrincipal == null)
            _cameraPrincipal = Camera.main;

        if (_cameraPrincipal == null)
            return;

        _ultimoPontoMira = CalcularPontoMira();
        float fatorSuavizacao = 1f - Mathf.Exp(-velocidadeAlinhamento * Time.deltaTime);

        // 1. Inclina o modelo 3D da arma primeiro (se atribuído), preservando o eixo original do .fbx
        if (armaVisualOpcional != null && armaVisualOpcional.gameObject.activeInHierarchy)
        {
            Quaternion alvoArma = CalcularRotacaoLimitada(armaVisualOpcional.position, _ultimoPontoMira) * _rotacaoLocalInicialArma;
            armaVisualOpcional.rotation = Quaternion.Slerp(armaVisualOpcional.rotation, alvoArma, fatorSuavizacao);
        }

        // 2. Aponta o Ponto_Disparo (Tps Nozzle) exatamente para o ponto de convergência
        if (pontoDisparo != null && pontoDisparo.gameObject.activeInHierarchy)
        {
            Quaternion alvoNozzle = CalcularRotacaoLimitada(pontoDisparo.position, _ultimoPontoMira);
            pontoDisparo.rotation = Quaternion.Slerp(pontoDisparo.rotation, alvoNozzle, fatorSuavizacao);
        }

        // 3. Sincroniza o PurifierVFX caso não seja filho de Ponto_Disparo
        if (purifierVFXOpcional != null && purifierVFXOpcional.gameObject.activeInHierarchy)
        {
            bool jaEhFilhoDoNozzle = pontoDisparo != null && purifierVFXOpcional.IsChildOf(pontoDisparo);
            if (!jaEhFilhoDoNozzle)
            {
                Quaternion alvoVfx = CalcularRotacaoLimitada(purifierVFXOpcional.position, _ultimoPontoMira);
                purifierVFXOpcional.rotation = Quaternion.Slerp(purifierVFXOpcional.rotation, alvoVfx, fatorSuavizacao);
            }
        }
    }

    private Vector3 CalcularPontoMira()
    {
        Ray raioCamera = _cameraPrincipal.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        int totalImpactos = Physics.RaycastNonAlloc(
            raioCamera,
            _bufferImpactos,
            alcanceMaximoMira,
            ~0,
            QueryTriggerInteraction.Collide
        );

        float menorDistancia = alcanceMaximoMira;
        Vector3 pontoAlvo = raioCamera.GetPoint(alcanceMaximoMira);

        for (int i = 0; i < totalImpactos; i++)
        {
            RaycastHit hit = _bufferImpactos[i];
            Collider col = hit.collider;

            if (col == null)
                continue;

            // Ignora colisores atrás/muito próximos da lente e o próprio jogador
            if (hit.distance < distanciaMinimaConvergencia || hit.distance >= menorDistancia)
                continue;

            if (col.transform.root == transform.root)
                continue;

            // Ignora triggers que NÃO são purificáveis (ex.: AguaRio ou Redoma_LimiteMundo)
            if (col.isTrigger && col.GetComponentInParent<IPurifiable>() == null)
                continue;

            menorDistancia = hit.distance;
            pontoAlvo = hit.point;
        }

        return pontoAlvo;
    }

    private Quaternion CalcularRotacaoLimitada(Vector3 origem, Vector3 destino)
    {
        Vector3 direcao = destino - origem;

        // Se o ponto ficar muito perto ou atrás do bico, usa a direção direta da câmera
        if (direcao.sqrMagnitude < 0.04f || Vector3.Dot(direcao.normalized, _cameraPrincipal.transform.forward) < 0.1f)
        {
            direcao = _cameraPrincipal.transform.forward;
        }

        direcao.Normalize();

        // Aplica limite seguro de inclinação vertical (pitch) sem distorcer o eixo horizontal (yaw)
        Vector3 direcaoHorizontal = new Vector3(direcao.x, 0f, direcao.z);
        if (direcaoHorizontal.sqrMagnitude < 0.0001f)
            return Quaternion.LookRotation(direcao, Vector3.up);

        float pitchAtual = -Mathf.Asin(Mathf.Clamp(direcao.y, -1f, 1f)) * Mathf.Rad2Deg;
        float pitchLimitado = Mathf.Clamp(pitchAtual, -anguloMaximoCima, -anguloMinimoBaixo);

        Quaternion rotacaoHorizontal = Quaternion.LookRotation(direcaoHorizontal.normalized, Vector3.up);
        return rotacaoHorizontal * Quaternion.Euler(pitchLimitado, 0f, 0f);
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || pontoDisparo == null)
            return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(pontoDisparo.position, _ultimoPontoMira);
        Gizmos.DrawWireSphere(_ultimoPontoMira, 0.15f);
    }
}
