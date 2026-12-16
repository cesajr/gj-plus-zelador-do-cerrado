// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Posiciona o Player_Survivalist e o Pickup_ArmaPurificadora em pontos distintos do Terrain,
/// garantindo distância segura da Fábrica, longe de água, barrancos, obstáculos e manchas existentes.
/// Executa em [DefaultExecutionOrder(-100)] para rodar ANTES do SpawnerManchasPoluicao (-50)
/// e do PlayerHealth (0), preservando o respawn e as zonas seguras automaticamente.
/// </summary>
[DefaultExecutionOrder(-100)]
public class SpawnerPlayerEArma : MonoBehaviour
{
    [Header("1. Objetos para Posicionar")]
    [Tooltip("Arraste Player_Survivalist (se arrastar PlayerSystem_Survivalist, o script localiza o CharacterController filho).")]
    [SerializeField] private Transform playerTransform;

    [Tooltip("Arraste o objeto Pickup_ArmaPurificadora da cena.")]
    [SerializeField] private Transform armaColetavelTransform;

    [SerializeField] private bool posicionarAoIniciar = true;
    [Tooltip("Semente fixa (> 0) repete as mesmas posições; 0 = sorteio novo a cada partida.")]
    [SerializeField] private int sementeAleatoria = 0;

    [Header("2. Referências do Cenário")]
    [Tooltip("Arraste diretamente o Terrain do Cerrado.")]
    [SerializeField] private Terrain terrainReferencia;

    [Tooltip("Arraste o objeto pai da Fábrica (o script calcula os limites reais pelos colisores/malhas).")]
    [SerializeField] private GameObject fabricaReferencia;

    [Tooltip("Opcional: arraste a Redoma_LimiteMundo para manter ambos dentro da área jogável.")]
    [SerializeField] private GameObject limiteJogavelOpcional;

    [Tooltip("Deixe 0 para detectar automaticamente pela Redoma_LimiteMundo; preencha apenas para limitar o raio manualmente.")]
    [Min(0f)] [SerializeField] private float raioLimiteManual = 0f;

    [Header("3. Regras de Distância")]
    [Tooltip("Distância mínima (em metros) da borda externa da Fábrica para o Player e para a Arma.")]
    [Min(5f)] [SerializeField] private float distanciaMinimaDaFabrica = 70f;

    [Tooltip("Distância mínima entre o Player e a Arma para garantir spawns bem separados.")]
    [Min(5f)] [SerializeField] private float distanciaMinimaEntrePlayerEArma = 25f;

    [Tooltip("Distância máxima entre o Player e a Arma para manter a exploração justa (0 = sem limite máximo).")]
    [Min(0f)] [SerializeField] private float distanciaMaximaEntrePlayerEArma = 95f;

    [Tooltip("Evita nascer em cima de manchas caso você use manchas fixas pré-geradas no Editor.")]
    [SerializeField] private bool evitarManchasExistentes = true;
    [Min(1f)] [SerializeField] private float distanciaMinimaDeManchas = 10f;

    [Header("4. Segurança de Terreno e Altura")]
    [Min(0f)] [SerializeField] private float margemBordaTerrain = 20f;
    [Range(0f, 45f)] [SerializeField] private float inclinacaoMaximaTerreno = 20f;
    [Min(0.2f)] [SerializeField] private float folgaLateralObstaculos = 1.4f;
    [SerializeField] private float offsetVerticalPlayer = 0.15f;
    [SerializeField] private float offsetVerticalArma = 1.0f;
    [Tooltip("Gira o jogador inicialmente para olhar em direção ao interior da área jogável.")]
    [SerializeField] private bool orientarPlayerParaInterior = true;
    [Min(20)] [SerializeField] private int maximoTentativas = 120;

    private readonly List<Vector3> _manchasExistentesCache = new List<Vector3>();

    private TerrainCollider _terrainCollider;
    private bool _temBoundsFabrica;
    private Bounds _boundsFabrica;
    private bool _temLimiteJogavel;
    private Vector3 _centroLimiteJogavel;
    private float _raioLimiteJogavel;

    private void Awake()
    {
        if (!posicionarAoIniciar)
            return;

        PosicionarPlayerEArma();
    }

    [ContextMenu("Testar Posicionamento no Editor")]
    public void TestarPosicionamentoNoEditor()
    {
        PosicionarPlayerEArma();
    }

    public void PosicionarPlayerEArma()
    {
        if (terrainReferencia == null || terrainReferencia.terrainData == null)
        {
            Debug.LogError($"[{nameof(SpawnerPlayerEArma)}] Atribua o Terrain em 'Terrain Referencia'.", this);
            return;
        }

        _terrainCollider = terrainReferencia.GetComponent<TerrainCollider>();
        if (_terrainCollider == null)
        {
            Debug.LogError($"[{nameof(SpawnerPlayerEArma)}] O Terrain '{terrainReferencia.name}' precisa de um TerrainCollider ativo.", this);
            return;
        }

        Transform alvoPlayer = ResolverTransformRealDoPlayer();
        PrepararCaches();

        System.Random rng = sementeAleatoria != 0
            ? new System.Random(sementeAleatoria)
            : new System.Random(Guid.NewGuid().GetHashCode());

        Bounds areaBusca = CalcularBoundsAmostragem();
        Vector3 posicaoPlayer = alvoPlayer != null ? alvoPlayer.position : transform.position;
        bool playerPosicionado = false;

        // 1. Sorteia e move o Player longe da fábrica
        if (alvoPlayer != null)
        {
            if (TentarEncontrarPontoValido(
                areaBusca,
                rng,
                exigirReferenciaDistancia: false,
                referenciaDistancia: Vector3.zero,
                distMinReferencia: 0f,
                distMaxReferencia: 0f,
                out Vector3 pontoChaoPlayer))
            {
                posicaoPlayer = pontoChaoPlayer + Vector3.up * offsetVerticalPlayer;
                Quaternion rotacaoPlayer = CalcularRotacaoInicialPlayer(posicaoPlayer, alvoPlayer.rotation);
                MoverPlayerComSeguranca(alvoPlayer, posicaoPlayer, rotacaoPlayer);
                playerPosicionado = true;
            }
            else
            {
                Debug.LogWarning(
                    $"[{nameof(SpawnerPlayerEArma)}] Não foi possível encontrar ponto válido para o Player. " +
                    "Reduza 'Distancia Minima Da Fabrica' ou aumente o raio da área jogável.",
                    this
                );
            }
        }

        // 2. Sorteia e move a Arma longe da fábrica e separada do Player
        if (armaColetavelTransform != null)
        {
            bool encontrouArma = TentarEncontrarPontoValido(
                areaBusca,
                rng,
                exigirReferenciaDistancia: true,
                referenciaDistancia: posicaoPlayer,
                distMinReferencia: distanciaMinimaEntrePlayerEArma,
                distMaxReferencia: distanciaMaximaEntrePlayerEArma,
                out Vector3 pontoChaoArma
            );

            // Fallback: se o limite máximo impediu encontrar um ponto, tenta sem limite máximo preservando distância mínima da fábrica e do player
            if (!encontrouArma && distanciaMaximaEntrePlayerEArma > 0f)
            {
                encontrouArma = TentarEncontrarPontoValido(
                    areaBusca,
                    rng,
                    exigirReferenciaDistancia: true,
                    referenciaDistancia: posicaoPlayer,
                    distMinReferencia: distanciaMinimaEntrePlayerEArma,
                    distMaxReferencia: 0f,
                    out pontoChaoArma
                );
            }

            if (encontrouArma)
            {
                armaColetavelTransform.position = pontoChaoArma + Vector3.up * offsetVerticalArma;
                Physics.SyncTransforms();

                float distReal = Vector3.Distance(
                    new Vector3(posicaoPlayer.x, 0f, posicaoPlayer.z),
                    new Vector3(pontoChaoArma.x, 0f, pontoChaoArma.z)
                );

                Debug.Log(
                    $"[{nameof(SpawnerPlayerEArma)}] Spawn concluído! Player={(playerPosicionado ? "OK" : "Mantido")} | " +
                    $"Distância Player ↔ Arma: {distReal:F1}m.",
                    this
                );
            }
            else
            {
                Debug.LogWarning(
                    $"[{nameof(SpawnerPlayerEArma)}] Não foi possível encontrar ponto válido para '{armaColetavelTransform.name}'. " +
                    "Verifique 'Distancia Minima Da Fabrica' e 'Distancia Minima Entre Player E Arma'.",
                    this
                );
            }
        }
    }

    private Transform ResolverTransformRealDoPlayer()
    {
        if (playerTransform == null)
        {
            PlayerHealth health = FindFirstObjectByType<PlayerHealth>();
            if (health != null)
                playerTransform = health.transform;
        }

        if (playerTransform == null)
            return null;

        // Se o usuário arrastou PlayerSystem_Survivalist (pai), pega o filho Player_Survivalist que possui o CharacterController
        CharacterController cc = playerTransform.GetComponent<CharacterController>();
        if (cc == null)
            cc = playerTransform.GetComponentInChildren<CharacterController>();

        return cc != null ? cc.transform : playerTransform;
    }

    private void MoverPlayerComSeguranca(Transform alvoPlayer, Vector3 novaPosicao, Quaternion novaRotacao)
    {
        CharacterController cc = alvoPlayer.GetComponent<CharacterController>();
        bool estavaHabilitado = cc != null && cc.enabled;

        if (estavaHabilitado)
            cc.enabled = false;

        alvoPlayer.SetPositionAndRotation(novaPosicao, novaRotacao);
        Physics.SyncTransforms();

        if (estavaHabilitado)
            cc.enabled = true;
    }

    private Quaternion CalcularRotacaoInicialPlayer(Vector3 posicaoPlayer, Quaternion rotacaoAtual)
    {
        if (!orientarPlayerParaInterior)
            return rotacaoAtual;

        Vector3 alvoOlhar = _temLimiteJogavel
            ? _centroLimiteJogavel
            : terrainReferencia.GetPosition() + terrainReferencia.terrainData.size * 0.5f;

        Vector3 direcao = alvoOlhar - posicaoPlayer;
        direcao.y = 0f;

        if (direcao.sqrMagnitude < 0.01f)
            return rotacaoAtual;

        return Quaternion.LookRotation(direcao.normalized, Vector3.up);
    }

    private void PrepararCaches()
    {
        _temBoundsFabrica = CalcularBoundsObjeto(fabricaReferencia, incluirTriggers: false, out _boundsFabrica);
        _temLimiteJogavel = CalcularLimiteJogavel(out _centroLimiteJogavel, out _raioLimiteJogavel);

        _manchasExistentesCache.Clear();
        if (evitarManchasExistentes)
        {
            ManchaPoluicao[] manchas = FindObjectsByType<ManchaPoluicao>(FindObjectsSortMode.None);
            for (int i = 0; i < manchas.Length; i++)
            {
                if (manchas[i] != null && !manchas[i].IsPurified)
                    _manchasExistentesCache.Add(manchas[i].transform.position);
            }
        }
    }

    private Bounds CalcularBoundsAmostragem()
    {
        Vector3 pos = terrainReferencia.GetPosition();
        Vector3 size = terrainReferencia.terrainData.size;

        float minX = pos.x + margemBordaTerrain;
        float maxX = pos.x + size.x - margemBordaTerrain;
        float minZ = pos.z + margemBordaTerrain;
        float maxZ = pos.z + size.z - margemBordaTerrain;

        if (_temLimiteJogavel)
        {
            minX = Mathf.Max(minX, _centroLimiteJogavel.x - _raioLimiteJogavel);
            maxX = Mathf.Min(maxX, _centroLimiteJogavel.x + _raioLimiteJogavel);
            minZ = Mathf.Max(minZ, _centroLimiteJogavel.z - _raioLimiteJogavel);
            maxZ = Mathf.Min(maxZ, _centroLimiteJogavel.z + _raioLimiteJogavel);
        }

        Bounds b = new Bounds();
        b.SetMinMax(new Vector3(minX, pos.y, minZ), new Vector3(maxX, pos.y + size.y, maxZ));
        return b;
    }

    private bool TentarEncontrarPontoValido(
        Bounds areaBusca,
        System.Random rng,
        bool exigirReferenciaDistancia,
        Vector3 referenciaDistancia,
        float distMinReferencia,
        float distMaxReferencia,
        out Vector3 pontoChao)
    {
        pontoChao = Vector3.zero;

        if (areaBusca.size.x <= 1f || areaBusca.size.z <= 1f)
            return false;

        float topoRay = terrainReferencia.GetPosition().y + terrainReferencia.terrainData.size.y + 80f;
        float distRay = terrainReferencia.terrainData.size.y + 160f;
        int waterLayer = LayerMask.NameToLayer("Water");

        float sqrMinRef = distMinReferencia * distMinReferencia;
        float sqrMaxRef = distMaxReferencia * distMaxReferencia;
        float sqrMinFabrica = distanciaMinimaDaFabrica * distanciaMinimaDaFabrica;
        float sqrMinMancha = distanciaMinimaDeManchas * distanciaMinimaDeManchas;

        for (int t = 0; t < maximoTentativas; t++)
        {
            float x = Mathf.Lerp(areaBusca.min.x, areaBusca.max.x, (float)rng.NextDouble());
            float z = Mathf.Lerp(areaBusca.min.z, areaBusca.max.z, (float)rng.NextDouble());

            if (!EstaDentroDoLimiteJogavel(x, z))
                continue;

            // 1. Checagem rápida de distância em relação ao Player (quando sorteando a Arma)
            if (exigirReferenciaDistancia)
            {
                float dx = x - referenciaDistancia.x;
                float dz = z - referenciaDistancia.z;
                float sqrDist = dx * dx + dz * dz;

                if (sqrDist < sqrMinRef)
                    continue;

                if (distMaxReferencia > 0f && sqrDist > sqrMaxRef)
                    continue;
            }

            // 2. Checagem rápida de distância a partir da borda externa da Fábrica
            if (_temBoundsFabrica)
            {
                Vector3 consultaFabrica = new Vector3(x, _boundsFabrica.center.y, z);
                Vector3 pontoMaisProximoFabrica = _boundsFabrica.ClosestPoint(consultaFabrica);
                float fx = x - pontoMaisProximoFabrica.x;
                float fz = z - pontoMaisProximoFabrica.z;

                if ((fx * fx + fz * fz) < sqrMinFabrica)
                    continue;
            }

            // 3. Raycast vertical para garantir chão aberto do Terrain (fora de água, telhados e pedras)
            Ray ray = new Ray(new Vector3(x, topoRay, z), Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(ray, distRay, ~0, QueryTriggerInteraction.Collide);
            if (hits.Length == 0)
                continue;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            bool bloqueadoPorAgua = false;
            RaycastHit? primeiroHitSolido = null;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;

                if (EhObjetoIgnorado(col))
                    continue;

                if (EhSuperficieAgua(col, waterLayer))
                {
                    bloqueadoPorAgua = true;
                    break;
                }

                if (col.isTrigger)
                    continue;

                primeiroHitSolido = hits[i];
                break;
            }

            if (bloqueadoPorAgua || !primeiroHitSolido.HasValue)
                continue;

            RaycastHit hit = primeiroHitSolido.Value;
            if (hit.collider != _terrainCollider)
                continue;

            if (Vector3.Angle(hit.normal, Vector3.up) > inclinacaoMaximaTerreno)
                continue;

            // 4. Evita manchas já existentes na cena (caso o usuário use manchas pré-geradas no Editor)
            if (evitarManchasExistentes && EstaPertoDeMancha(hit.point, sqrMinMancha))
                continue;

            // 5. Checa folga lateral contra árvores, pedras ou cercas
            if (!TemFolgaLateralLivre(hit.point))
                continue;

            pontoChao = hit.point;
            return true;
        }

        return false;
    }

    private bool EstaPertoDeMancha(Vector3 ponto, float sqrMinMancha)
    {
        for (int i = 0; i < _manchasExistentesCache.Count; i++)
        {
            Vector3 delta = ponto - _manchasExistentesCache[i];
            delta.y = 0f;
            if (delta.sqrMagnitude < sqrMinMancha)
                return true;
        }
        return false;
    }

    private bool TemFolgaLateralLivre(Vector3 pontoChao)
    {
        if (folgaLateralObstaculos <= 0.05f)
            return true;

        Vector3 centroEsfera = pontoChao + Vector3.up * (folgaLateralObstaculos + 0.25f);
        Collider[] proximos = Physics.OverlapSphere(centroEsfera, folgaLateralObstaculos, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < proximos.Length; i++)
        {
            Collider col = proximos[i];
            if (col == null || col == _terrainCollider)
                continue;

            if (EhObjetoIgnorado(col))
                continue;

            return false;
        }

        return true;
    }

    private bool EhObjetoIgnorado(Collider col)
    {
        if (limiteJogavelOpcional != null && col.transform.IsChildOf(limiteJogavelOpcional.transform))
            return true;

        if (playerTransform != null && col.transform.root == playerTransform.root)
            return true;

        if (armaColetavelTransform != null && col.transform.IsChildOf(armaColetavelTransform))
            return true;

        return false;
    }

    private bool EhSuperficieAgua(Collider col, int waterLayer)
    {
        if (waterLayer >= 0 && col.gameObject.layer == waterLayer)
            return true;

        return col.GetComponent<AguaRio>() != null || col.GetComponentInParent<AguaRio>() != null;
    }

    private bool CalcularLimiteJogavel(out Vector3 centro, out float raio)
    {
        centro = Vector3.zero;
        raio = 0f;

        if (limiteJogavelOpcional == null)
            return false;

        if (raioLimiteManual > 0f)
        {
            centro = limiteJogavelOpcional.transform.position;
            raio = raioLimiteManual;
            return true;
        }

        if (CalcularBoundsObjeto(limiteJogavelOpcional, incluirTriggers: true, out Bounds b))
        {
            centro = b.center;
            raio = Mathf.Max(1f, Mathf.Min(b.extents.x, b.extents.z) - 8f);
            return true;
        }

        return false;
    }

    private bool EstaDentroDoLimiteJogavel(float x, float z)
    {
        if (!_temLimiteJogavel)
            return true;

        float dx = x - _centroLimiteJogavel.x;
        float dz = z - _centroLimiteJogavel.z;
        return (dx * dx + dz * dz) <= (_raioLimiteJogavel * _raioLimiteJogavel);
    }

    private bool CalcularBoundsObjeto(GameObject obj, bool incluirTriggers, out Bounds boundsCombinados)
    {
        boundsCombinados = default;
        if (obj == null)
            return false;

        Collider[] colliders = obj.GetComponentsInChildren<Collider>();
        bool inicializado = false;

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider col = colliders[i];
            if (col == null || !col.enabled) continue;
            if (!incluirTriggers && col.isTrigger) continue;

            if (!inicializado)
            {
                boundsCombinados = col.bounds;
                inicializado = true;
            }
            else
            {
                boundsCombinados.Encapsulate(col.bounds);
            }
        }

        if (inicializado)
            return true;

        // Fallback por Renderer caso a fábrica ainda tenha partes sem Collider
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            if (!inicializado)
            {
                boundsCombinados = renderers[i].bounds;
                inicializado = true;
            }
            else
            {
                boundsCombinados.Encapsulate(renderers[i].bounds);
            }
        }

        if (!inicializado)
        {
            boundsCombinados = new Bounds(obj.transform.position, Vector3.one);
        }

        return true;
    }

    private void OnDrawGizmosSelected()
    {
        // Área de exclusão da Fábrica (vermelho)
        if (CalcularBoundsObjeto(fabricaReferencia, incluirTriggers: false, out Bounds bFabrica))
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.85f);
            Gizmos.DrawWireCube(bFabrica.center, bFabrica.size);
            float raioVisual = Mathf.Max(bFabrica.extents.x, bFabrica.extents.z) + distanciaMinimaDaFabrica;
            DesenharCirculoHorizontal(bFabrica.center, raioVisual, 40);
        }

        // Limite jogável (amarelo)
        if (CalcularLimiteJogavel(out Vector3 centroLim, out float raioLim))
        {
            Gizmos.color = Color.yellow;
            DesenharCirculoHorizontal(centroLim, raioLim, 48);
        }

        // Linha ciano mostrando a separação atual entre Player e Arma
        Transform alvoPlayer = ResolverTransformRealDoPlayer();
        if (alvoPlayer != null && armaColetavelTransform != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(alvoPlayer.position + Vector3.up, armaColetavelTransform.position + Vector3.up);
            Gizmos.DrawWireSphere(alvoPlayer.position + Vector3.up, 1.2f);
            Gizmos.DrawWireSphere(armaColetavelTransform.position, 1.2f);
        }
    }

    private void DesenharCirculoHorizontal(Vector3 centro, float raio, int segmentos)
    {
        float passo = (Mathf.PI * 2f) / segmentos;
        Vector3 anterior = centro + new Vector3(raio, 0f, 0f);

        for (int i = 1; i <= segmentos; i++)
        {
            float ang = passo * i;
            Vector3 atual = centro + new Vector3(Mathf.Cos(ang) * raio, 0f, Mathf.Sin(ang) * raio);
            Gizmos.DrawLine(anterior, atual);
            anterior = atual;
        }
    }
}

