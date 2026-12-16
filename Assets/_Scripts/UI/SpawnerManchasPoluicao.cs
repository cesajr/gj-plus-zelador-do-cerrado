// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawna instâncias de ManchaPoluicao usando referências reais da cena
/// (Terrain do Cerrado, Fábrica, Rio ou outras estruturas) em vez de zonas manuais.
/// Calcula Bounds reais, diferencia chão interno de telhados por checagem de espaço livre
/// e roda antes do HUDPrototipo.Start() ([DefaultExecutionOrder(-50)]) para contagem exata.
/// </summary>
[DefaultExecutionOrder(-50)]
public class SpawnerManchasPoluicao : MonoBehaviour
{
    public enum ModoSuperficieEstrutura
    {
        [Tooltip("Ignora telhados e prioriza pisos internos ou pátios onde o jogador consegue andar.")]
        PisoInternoSemTelhado,

        [Tooltip("Usa a superfície mais alta do objeto (bom para pátios abertos, plataformas ou telhados acessíveis).")]
        SuperficieMaisAlta,

        [Tooltip("Usa colisores Is Trigger do objeto (ideal para arrastar o Rio_Cerrado e gerar manchas na água).")]
        SuperficieTriggerAgua
    }

    [Serializable]
    public class AlvoEstrutura
    {
        public string nome = "Fabrica";
        [Tooltip("Arraste diretamente o GameObject da Fábrica, galpão, pátio ou Rio_Cerrado da Hierarchy.")]
        public GameObject objetoReferencia;
        [Min(0)] public int quantidade = 6;
        public ModoSuperficieEstrutura modoSuperficie = ModoSuperficieEstrutura.PisoInternoSemTelhado;

        [Tooltip("Marque se a estrutura não tiver malha própria de chão e usar o próprio Terrain como piso interno.")]
        public bool aceitarTerrainComoPiso = true;
        [Range(0f, 65f)] public float inclinacaoMaximaGraus = 25f;
        public float offsetVertical = 0.05f;
        public Color corGizmo = new Color(1f, 0.45f, 0.1f, 0.9f);
    }

    [Header("1. Prefab da Mancha e Execução")]
    [Tooltip("Arraste o Prefab da Mancha_Poluicao (pode adicionar mais de uma variação).")]
    [SerializeField] private ManchaPoluicao[] prefabsMancha;
    [Tooltip("Marcado = gera automaticamente no Play. Desmarcado = mantém fixa a prévia gerada no Editor.")]
    [SerializeField] private bool spawnarAoIniciar = true;
    [Tooltip("Semente fixa (> 0) repete o mesmo layout; 0 = aleatório a cada execução.")]
    [SerializeField] private int sementeAleatoria = 0;

    [Header("2. Referência do Terrain (Cerrado)")]
    [Tooltip("Arraste diretamente o Terrain da cena.")]
    [SerializeField] private Terrain terrainReferencia;
    [Min(0)] [SerializeField] private int quantidadeNoTerrain = 10;
    [Tooltip("Distância mínima das bordas externas do Terrain.")]
    [Min(0f)] [SerializeField] private float margemBordaTerrain = 15f;
    [Range(0f, 65f)] [SerializeField] private float inclinacaoMaximaTerrain = 28f;
    [Tooltip("Evita que manchas do Terrain nasçam embaixo do Rio_Cerrado.")]
    [SerializeField] private bool evitarAguaNoTerrain = true;
    [SerializeField] private float offsetVerticalTerrain = 0.05f;

    [Header("3. Referências de Estruturas (Fábrica, Galpões, Rio...)")]
    [SerializeField] private AlvoEstrutura[] estruturasAlvo;

    [Header("4. Limite Jogável e Segurança")]
    [Tooltip("Opcional: arraste a Redoma_LimiteMundo para manter todas as manchas do Terrain dentro do limite jogável.")]
    [SerializeField] private GameObject limiteJogavelOpcional;
    [Tooltip("Deixe 0 para detectar o raio automaticamente pela Redoma_LimiteMundo; preencha apenas se quiser sobrescrever.")]
    [Min(0f)] [SerializeField] private float raioLimiteManual = 0f;

    [Tooltip("Arraste o Pickup_ArmaPurificadora ou pontos que devem ficar livres. O Player já é detectado automaticamente.")]
    [SerializeField] private Transform[] pontosSegurosParaEvitar;
    [Min(1f)] [SerializeField] private float raioSegurancaPontos = 12f;

    [Header("5. Espaçamento, Folga Física e Variação")]
    [Min(0.5f)] [SerializeField] private float distanciaMinimaEntreManchas = 6f;
    [Tooltip("Altura mínima livre acima da mancha (garante que o jogador consiga chegar até ela e descarta pisos soterrados).")]
    [Min(0.5f)] [SerializeField] private float alturaLivreJogador = 2.0f;
    [Tooltip("Folga lateral para evitar manchas nascendo encravadas dentro de paredes ou máquinas (0 = desativa).")]
    [Min(0f)] [SerializeField] private float folgaLateralParedes = 0.65f;
    [Min(0.2f)] [SerializeField] private float escalaMinima = 0.85f;
    [Min(0.2f)] [SerializeField] private float escalaMaxima = 1.35f;
    [SerializeField] private bool rotacaoAleatoriaEmY = true;
    [Min(10)] [SerializeField] private int tentativasPorMancha = 40;

    private readonly List<Vector3> _posicoesOcupadas = new List<Vector3>();
    private readonly List<Vector3> _pontosSegurosCache = new List<Vector3>();
    private readonly List<RaycastHit> _hitsValidosBuffer = new List<RaycastHit>(16);

    private TerrainCollider _terrainCollider;
    private bool _temLimiteJogavel;
    private Vector3 _centroLimiteJogavel;
    private float _raioLimiteJogavel;

    private void Awake()
    {
        if (!spawnarAoIniciar)
            return;

        GerarManchas(emModoEditor: false);
    }

    [ContextMenu("Gerar Prévia no Editor")]
    public void GerarPreviaNoEditor()
    {
        GerarManchas(emModoEditor: !Application.isPlaying);
    }

    [ContextMenu("Limpar Manchas Geradas")]
    public void LimparManchasGeradas()
    {
        bool modoEditor = !Application.isPlaying;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform filho = transform.GetChild(i);
            if (filho.GetComponent<ManchaPoluicao>() == null)
                continue;

            if (modoEditor)
                DestroyImmediate(filho.gameObject);
            else
                Destroy(filho.gameObject);
        }

        _posicoesOcupadas.Clear();
    }

    public void GerarManchas(bool emModoEditor)
    {
        if (prefabsMancha == null || prefabsMancha.Length == 0)
        {
            Debug.LogError($"[{nameof(SpawnerManchasPoluicao)}] Atribua pelo menos um Prefab de ManchaPoluicao em 'Prefabs Mancha'.", this);
            return;
        }

        LimparManchasGeradas();
        PrepararCaches();

        System.Random rng = sementeAleatoria != 0
            ? new System.Random(sementeAleatoria)
            : new System.Random(Guid.NewGuid().GetHashCode());

        int totalGerado = 0;

        // 1. Primeiro popula as estruturas (Fábrica, Rio, etc.) para reservar prioridade nos locais-chave
        if (estruturasAlvo != null)
        {
            for (int i = 0; i < estruturasAlvo.Length; i++)
            {
                totalGerado += GerarNaEstrutura(estruturasAlvo[i], rng, emModoEditor);
            }
        }

        // 2. Depois popula o Terrain do Cerrado ao redor (ignorando automaticamente onde já há prédios/obstáculos)
        if (terrainReferencia != null && quantidadeNoTerrain > 0)
        {
            totalGerado += GerarNoTerrain(rng, emModoEditor);
        }

        Debug.Log($"[{nameof(SpawnerManchasPoluicao)}] Total de manchas geradas: {totalGerado}.", this);
    }

    private void PrepararCaches()
    {
        _terrainCollider = terrainReferencia != null ? terrainReferencia.GetComponent<TerrainCollider>() : null;

        // Cache de pontos seguros (Pickup + Player)
        _pontosSegurosCache.Clear();
        if (pontosSegurosParaEvitar != null)
        {
            for (int i = 0; i < pontosSegurosParaEvitar.Length; i++)
            {
                if (pontosSegurosParaEvitar[i] != null)
                    _pontosSegurosCache.Add(pontosSegurosParaEvitar[i].position);
            }
        }

        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        if (player != null)
            _pontosSegurosCache.Add(player.transform.position);

        // Limite jogável (Redoma_LimiteMundo)
        _temLimiteJogavel = CalcularLimiteJogavel(out _centroLimiteJogavel, out _raioLimiteJogavel);
    }

    #region Spawn no Terrain (Cerrado)
    private int GerarNoTerrain(System.Random rng, bool emModoEditor)
    {
        if (_terrainCollider == null || terrainReferencia.terrainData == null)
        {
            Debug.LogWarning($"[{nameof(SpawnerManchasPoluicao)}] O Terrain '{terrainReferencia.name}' precisa ter um TerrainCollider ativo.", this);
            return 0;
        }

        Bounds areaTerrain = CalcularBoundsAmostragemTerrain();
        if (areaTerrain.size.x <= 1f || areaTerrain.size.z <= 1f)
            return 0;

        float topoRay = terrainReferencia.GetPosition().y + terrainReferencia.terrainData.size.y + 80f;
        float distRay = terrainReferencia.terrainData.size.y + 160f;
        int waterLayer = LayerMask.NameToLayer("Water");

        int geradas = 0;
        int maxTentativas = quantidadeNoTerrain * tentativasPorMancha;

        for (int t = 0; t < maxTentativas && geradas < quantidadeNoTerrain; t++)
        {
            float x = Mathf.Lerp(areaTerrain.min.x, areaTerrain.max.x, (float)rng.NextDouble());
            float z = Mathf.Lerp(areaTerrain.min.z, areaTerrain.max.z, (float)rng.NextDouble());

            if (!EstaDentroDoLimiteJogavel(x, z))
                continue;

            Ray ray = new Ray(new Vector3(x, topoRay, z), Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(ray, distRay, ~0, QueryTriggerInteraction.Collide);
            if (hits.Length == 0)
                continue;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            bool encontrouAguaAcima = false;
            RaycastHit? primeiroHitSolido = null;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;

                // Ignora a própria Redoma_LimiteMundo
                if (limiteJogavelOpcional != null && col.transform.IsChildOf(limiteJogavelOpcional.transform))
                    continue;

                if (evitarAguaNoTerrain && EhSuperficieAgua(col, waterLayer))
                {
                    encontrouAguaAcima = true;
                    break;
                }

                if (col.isTrigger)
                    continue;

                primeiroHitSolido = hits[i];
                break;
            }

            if (encontrouAguaAcima || !primeiroHitSolido.HasValue)
                continue;

            RaycastHit hitChao = primeiroHitSolido.Value;

            // Só aceita se o primeiro objeto sólido atingido for o próprio Terrain (exclui fábrica, pedras e telhados)
            if (hitChao.collider != _terrainCollider)
                continue;

            if (Vector3.Angle(hitChao.normal, Vector3.up) > inclinacaoMaximaTerrain)
                continue;

            Vector3 candidato = hitChao.point + hitChao.normal * offsetVerticalTerrain;

            if (!PassaChecagensDeSeguranca(candidato, hitChao.normal, checarFolgaParedes: true, ignorarColliderDoChao: _terrainCollider))
                continue;

            Quaternion rotacao = CalcularRotacaoMancha(hitChao.normal, alinharInclinacao: true, rng);
            InstanciarMancha(candidato, rotacao, rng, $"Mancha_Cerrado_{geradas + 1:00}", emModoEditor);
            _posicoesOcupadas.Add(candidato);
            geradas++;
        }

        if (geradas < quantidadeNoTerrain)
        {
            Debug.LogWarning($"[{nameof(SpawnerManchasPoluicao)}] Terrain gerou {geradas}/{quantidadeNoTerrain} manchas. Verifique 'Distancia Minima Entre Manchas' ou o raio do limite jogável.", this);
        }

        return geradas;
    }

    private Bounds CalcularBoundsAmostragemTerrain()
    {
        Vector3 pos = terrainReferencia.GetPosition();
        Vector3 size = terrainReferencia.terrainData.size;

        float minX = pos.x + margemBordaTerrain;
        float maxX = pos.x + size.x - margemBordaTerrain;
        float minZ = pos.z + margemBordaTerrain;
        float maxZ = pos.z + size.z - margemBordaTerrain;

        // Intersecta com o quadrado envolvente da Redoma_LimiteMundo para não desperdiçar tentativas fora dela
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
    #endregion

    #region Spawn em Estruturas (Fábrica, Galpões, Rio)
    private int GerarNaEstrutura(AlvoEstrutura alvo, System.Random rng, bool emModoEditor)
    {
        if (alvo == null || alvo.objetoReferencia == null || alvo.quantidade <= 0)
            return 0;

        bool modoTrigger = alvo.modoSuperficie == ModoSuperficieEstrutura.SuperficieTriggerAgua;
        if (!TentarCalcularBoundsObjeto(alvo.objetoReferencia, incluirTriggers: modoTrigger, out Bounds boundsEstrutura))
        {
            Debug.LogWarning($"[{nameof(SpawnerManchasPoluicao)}] '{alvo.objetoReferencia.name}' não possui Colliders válidos para posicionar manchas.", alvo.objetoReferencia);
            return 0;
        }

        float topoRay = boundsEstrutura.max.y + 8f;
        float distRay = boundsEstrutura.size.y + 24f;

        int geradas = 0;
        int maxTentativas = alvo.quantidade * tentativasPorMancha;

        for (int t = 0; t < maxTentativas && geradas < alvo.quantidade; t++)
        {
            float x = Mathf.Lerp(boundsEstrutura.min.x, boundsEstrutura.max.x, (float)rng.NextDouble());
            float z = Mathf.Lerp(boundsEstrutura.min.z, boundsEstrutura.max.z, (float)rng.NextDouble());

            Ray ray = new Ray(new Vector3(x, topoRay, z), Vector3.down);
            QueryTriggerInteraction triggerMode = modoTrigger ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
            RaycastHit[] hits = Physics.RaycastAll(ray, distRay, ~0, triggerMode);
            if (hits.Length == 0)
                continue;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            if (!SelecionarMelhorHitEstrutura(alvo, boundsEstrutura, hits, out RaycastHit hitEscolhido))
                continue;

            Vector3 candidato = hitEscolhido.point + hitEscolhido.normal * alvo.offsetVertical;

            if (!PassaChecagensDeSeguranca(
                    candidato,
                    hitEscolhido.normal,
                    checarFolgaParedes: !modoTrigger,
                    ignorarColliderDoChao: hitEscolhido.collider))
            {
                continue;
            }

            Quaternion rotacao = CalcularRotacaoMancha(hitEscolhido.normal, alinharInclinacao: !modoTrigger, rng);
            string prefixo = string.IsNullOrWhiteSpace(alvo.nome) ? alvo.objetoReferencia.name : alvo.nome;
            InstanciarMancha(candidato, rotacao, rng, $"Mancha_{prefixo}_{geradas + 1:00}", emModoEditor);
            _posicoesOcupadas.Add(candidato);
            geradas++;
        }

        if (geradas < alvo.quantidade)
        {
            Debug.LogWarning(
                $"[{nameof(SpawnerManchasPoluicao)}] Estrutura '{alvo.objetoReferencia.name}' gerou {geradas}/{alvo.quantidade} manchas. " +
                "Confira se o piso interno possui Collider (ou marque 'Aceitar Terrain Como Piso') e se 'Distancia Minima Entre Manchas' cabe na área.",
                alvo.objetoReferencia
            );
        }

        return geradas;
    }

    private bool SelecionarMelhorHitEstrutura(AlvoEstrutura alvo, Bounds boundsEstrutura, RaycastHit[] hitsOrdenados, out RaycastHit escolhido)
    {
        escolhido = default;
        Transform raizAlvo = alvo.objetoReferencia.transform;

        // Caso 1: Superfície de água/trigger (ex.: Rio_Cerrado)
        if (alvo.modoSuperficie == ModoSuperficieEstrutura.SuperficieTriggerAgua)
        {
            for (int i = 0; i < hitsOrdenados.Length; i++)
            {
                Collider col = hitsOrdenados[i].collider;
                if (col == null) continue;

                // Se algum objeto sólido (ponte, pedra, parede) estiver acima da água, rejeita o ponto
                if (!col.isTrigger && !col.transform.IsChildOf(raizAlvo))
                    return false;

                if (col.transform.IsChildOf(raizAlvo) && Vector3.Angle(hitsOrdenados[i].normal, Vector3.up) <= alvo.inclinacaoMaximaGraus)
                {
                    escolhido = hitsOrdenados[i];
                    return true;
                }
            }
            return false;
        }

        // Caso 2: Pisos sólidos (Fábrica, pátios, galpões)
        _hitsValidosBuffer.Clear();

        for (int i = 0; i < hitsOrdenados.Length; i++)
        {
            RaycastHit hit = hitsOrdenados[i];
            Collider col = hit.collider;
            if (col == null || col.isTrigger) continue;

            bool pertenceEstrutura = col.transform.IsChildOf(raizAlvo);
            bool pertenceTerrain = alvo.aceitarTerrainComoPiso && _terrainCollider != null && col == _terrainCollider;

            if (!pertenceEstrutura && !pertenceTerrain)
                continue;

            if (Vector3.Angle(hit.normal, Vector3.up) > alvo.inclinacaoMaximaGraus)
                continue;

            // Garante espaço livre acima do ponto (descarta o Terrain soterrado abaixo do piso de concreto e áreas sob máquinas baixas)
            if (!TemEspacoLivreAcima(hit.point, col))
                continue;

            _hitsValidosBuffer.Add(hit);
        }

        if (_hitsValidosBuffer.Count == 0)
            return false;

        if (alvo.modoSuperficie == ModoSuperficieEstrutura.SuperficieMaisAlta)
        {
            escolhido = _hitsValidosBuffer[0];
            return true;
        }

        // Modo PisoInternoSemTelhado: escolhe o piso caminhável mais baixo (automaticamente ignora o telhado acima dele)
        RaycastHit candidatoMaisBaixo = _hitsValidosBuffer[_hitsValidosBuffer.Count - 1];

        // Se o prédio for alto (> 4m) e o único ponto encontrado estiver no topo (últimos 25% da altura), é telhado de bloco fechado
        if (_hitsValidosBuffer.Count == 1 &&
            boundsEstrutura.size.y > 4f &&
            candidatoMaisBaixo.point.y > boundsEstrutura.min.y + boundsEstrutura.size.y * 0.75f)
        {
            return false;
        }

        escolhido = candidatoMaisBaixo;
        return true;
    }
    #endregion

    #region Validações Físicas e Utilitários
    private bool TemEspacoLivreAcima(Vector3 pontoSuperficie, Collider colliderChao)
    {
        float distLivre = Mathf.Max(0.2f, alturaLivreJogador - 0.15f);
        Vector3 origem = pontoSuperficie + Vector3.up * 0.15f;

        RaycastHit[] acima = Physics.RaycastAll(origem, Vector3.up, distLivre, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < acima.Length; i++)
        {
            if (acima[i].collider == null || acima[i].collider == colliderChao)
                continue;

            if (limiteJogavelOpcional != null && acima[i].collider.transform.IsChildOf(limiteJogavelOpcional.transform))
                continue;

            return false;
        }

        return true;
    }

    private bool PassaChecagensDeSeguranca(Vector3 candidato, Vector3 normalChao, bool checarFolgaParedes, Collider ignorarColliderDoChao)
    {
        // 1. Mantém distância segura do jogador e do Pickup_ArmaPurificadora
        float sqrSeg = raioSegurancaPontos * raioSegurancaPontos;
        for (int i = 0; i < _pontosSegurosCache.Count; i++)
        {
            Vector3 delta = candidato - _pontosSegurosCache[i];
            delta.y = 0f;
            if (delta.sqrMagnitude < sqrSeg)
                return false;
        }

        // 2. Mantém espaçamento mínimo entre manchas
        float sqrMinDist = distanciaMinimaEntreManchas * distanciaMinimaEntreManchas;
        for (int i = 0; i < _posicoesOcupadas.Count; i++)
        {
            if ((candidato - _posicoesOcupadas[i]).sqrMagnitude < sqrMinDist)
                return false;
        }

        // 3. Evita encravar a mancha em paredes, pilares ou troncos de árvore
        if (checarFolgaParedes && folgaLateralParedes > 0.05f)
        {
            Vector3 centroEsfera = candidato + normalChao * (folgaLateralParedes + 0.18f);
            Collider[] proximos = Physics.OverlapSphere(centroEsfera, folgaLateralParedes, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < proximos.Length; i++)
            {
                Collider col = proximos[i];
                if (col == null || col == ignorarColliderDoChao)
                    continue;

                if (limiteJogavelOpcional != null && col.transform.IsChildOf(limiteJogavelOpcional.transform))
                    continue;

                return false;
            }
        }

        return true;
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

        if (TentarCalcularBoundsObjeto(limiteJogavelOpcional, incluirTriggers: true, out Bounds b))
        {
            centro = b.center;
            raio = Mathf.Max(1f, Mathf.Min(b.extents.x, b.extents.z) - 4f);
            return true;
        }

        Renderer rend = limiteJogavelOpcional.GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            centro = rend.bounds.center;
            raio = Mathf.Max(1f, Mathf.Min(rend.bounds.extents.x, rend.bounds.extents.z) - 4f);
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

    private bool TentarCalcularBoundsObjeto(GameObject obj, bool incluirTriggers, out Bounds boundsCombinados)
    {
        boundsCombinados = default;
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

        return inicializado;
    }

    private Quaternion CalcularRotacaoMancha(Vector3 normalChao, bool alinharInclinacao, System.Random rng)
    {
        float rotY = rotacaoAleatoriaEmY ? (float)rng.NextDouble() * 360f : 0f;
        Quaternion giroY = Quaternion.Euler(0f, rotY, 0f);
        return alinharInclinacao
            ? Quaternion.FromToRotation(Vector3.up, normalChao) * giroY
            : giroY;
    }

    private void InstanciarMancha(Vector3 posicao, Quaternion rotacao, System.Random rng, string nomeInstancia, bool emModoEditor)
    {
        ManchaPoluicao prefab = prefabsMancha[rng.Next(prefabsMancha.Length)];
        if (prefab == null) return;

        ManchaPoluicao instancia = null;

#if UNITY_EDITOR
        if (emModoEditor && UnityEditor.PrefabUtility.IsPartOfPrefabAsset(prefab))
        {
            instancia = UnityEditor.PrefabUtility.InstantiatePrefab(prefab, transform) as ManchaPoluicao;
            if (instancia != null)
            {
                instancia.transform.SetPositionAndRotation(posicao, rotacao);
            }
        }
#endif

        if (instancia == null)
        {
            instancia = Instantiate(prefab, posicao, rotacao, transform);
        }

        instancia.name = nomeInstancia;

        float minEsc = Mathf.Min(escalaMinima, escalaMaxima);
        float maxEsc = Mathf.Max(escalaMinima, escalaMaxima);
        float fator = Mathf.Lerp(minEsc, maxEsc, (float)rng.NextDouble());
        instancia.transform.localScale = prefab.transform.localScale * fator;
    }
    #endregion

    private void OnDrawGizmosSelected()
    {
        // Desenha os Bounds reais de cada estrutura referenciada (Fábrica, Rio, etc.)
        if (estruturasAlvo != null)
        {
            for (int i = 0; i < estruturasAlvo.Length; i++)
            {
                AlvoEstrutura alvo = estruturasAlvo[i];
                if (alvo == null || alvo.objetoReferencia == null) continue;

                bool incluirTriggers = alvo.modoSuperficie == ModoSuperficieEstrutura.SuperficieTriggerAgua;
                if (TentarCalcularBoundsObjeto(alvo.objetoReferencia, incluirTriggers, out Bounds b))
                {
                    Gizmos.color = alvo.corGizmo;
                    Gizmos.DrawWireCube(b.center, b.size);
                }
            }
        }

        // Desenha o limite jogável detectado na Redoma_LimiteMundo
        if (CalcularLimiteJogavel(out Vector3 centroLim, out float raioLim))
        {
            Gizmos.color = Color.yellow;
            DesenharCirculoHorizontal(centroLim, raioLim, 48);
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
