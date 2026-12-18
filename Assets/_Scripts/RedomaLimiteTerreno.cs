// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using UnityEngine;

/// <summary>
/// Cria uma redoma quadrada transparente (Cube com Render Face = Back) e 4 paredes físicas
/// de BoxCollider centralizadas no Terrain, preservando os cantos do mapa (ex.: fábrica).
/// Anexe ao GameObject vazio 'Redoma_LimiteMundo' na cena.
/// </summary>
public class RedomaLimiteTerreno : MonoBehaviour
{
    [Header("Referências da Cena")]
    [Tooltip("Arraste o Terrain (1000 x 1000 x 400) para calcular o centro e o tamanho automaticamente.")]
    [SerializeField] private Terrain terrenoAlvo;

    [Tooltip("Filho com Mesh Cube (sem Collider e com Material URP Render Face = Back).")]
    [SerializeField] private Renderer redomaVisual;

    [Tooltip("Opcional: Transform do Player_Survivalist. Se vazio, encontra automaticamente.")]
    [SerializeField] private Transform playerTransform;

    [Header("Dimensões da Redoma Quadrada")]
    [Tooltip("Redução percentual em relação ao Terrain. 5% em 1000m gera 950x950m (25m de margem em cada lado).")]
    [Range(0f, 30f)]
    [SerializeField] private float reducaoPercentual = 5f;

    [Tooltip("Usado apenas se 'Terreno Alvo' estiver vazio.")]
    [SerializeField] private Vector3 tamanhoManual = new Vector3(950f, 400f, 950f);

    [Tooltip("Folga vertical acima da altura máxima do Terrain (ex.: 400 + 80 = 480m).")]
    [SerializeField] private float alturaExtraAcimaTerreno = 80f;

    [Tooltip("Profundidade abaixo da base do Terrain para evitar brechas em vales.")]
    [SerializeField] private float profundidadeAbaixoBase = 50f;

    [Header("Colisão (4 Paredes + Teto Opcional)")]
    [SerializeField] private bool criarTetoFisico = true;

    [Tooltip("Espessura das paredes invisíveis (evita atravessamento em alta velocidade).")]
    [SerializeField] private float espessuraParede = 6f;

    [Tooltip("Layer das paredes (Ignore Raycast impede bloqueio da mira e do jato purificador).")]
    [SerializeField] private string nomeLayerColisao = "Ignore Raycast";

    [Header("Fade Visual por Proximidade (URP)")]
    [Tooltip("Exibe a malha da redoma. As paredes físicas continuam ativas com o visual desligado.")]
    [SerializeField] private bool exibirRedomaVisual = false;

    [Tooltip("Fica quase invisível no interior do mapa e ganha opacidade perto de qualquer uma das 4 paredes.")]
    [SerializeField] private bool usarFadePorProximidade = true;

    [SerializeField] private Color corBaseRedoma = new Color(0.4f, 0.88f, 1f, 1f);

    [Range(0f, 1f)]
    [SerializeField] private float alphaMinimoNoCentro = 0.04f;

    [Range(0f, 1f)]
    [SerializeField] private float alphaMaximoNaBorda = 0.35f;

    [Tooltip("A quantos metros da parede mais próxima a redoma começa a aparecer.")]
    [SerializeField] private float distanciaParaAparecer = 60f;

    [SerializeField] private float velocidadeFade = 8f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    private Vector3 _centroCaixa;
    private float _larguraUtil;
    private float _comprimentoUtil;
    private float _alturaTotal;

    private MaterialPropertyBlock _propBlock;
    private int _colorPropertyId;
    private float _alphaAtual;

    private void Awake()
    {
        CalcularGeometria();
        ConfigurarMalhaVisual();
        GerarParedesDeColisao();
        InicializarMaterialFade();
    }

    private void Start()
    {
        if (playerTransform == null)
        {
            CharacterController cc = FindFirstObjectByType<CharacterController>();
            if (cc != null) playerTransform = cc.transform;
        }
    }

    private void Update()
    {
        if (!exibirRedomaVisual || !usarFadePorProximidade || redomaVisual == null || playerTransform == null) return;

        float meiaLargura = _larguraUtil * 0.5f;
        float meioComprimento = _comprimentoUtil * 0.5f;

        // Distância horizontal até a parede mais próxima em X (Leste/Oeste) e Z (Norte/Sul)
        float distParedeX = meiaLargura - Mathf.Abs(playerTransform.position.x - _centroCaixa.x);
        float distParedeZ = meioComprimento - Mathf.Abs(playerTransform.position.z - _centroCaixa.z);
        float distanciaAteABorda = Mathf.Max(0f, Mathf.Min(distParedeX, distParedeZ));

        float proximidade = 1f - Mathf.Clamp01(distanciaAteABorda / Mathf.Max(distanciaParaAparecer, 0.1f));
        float alphaAlvo = Mathf.Lerp(alphaMinimoNoCentro, alphaMaximoNaBorda, proximidade);

        _alphaAtual = Mathf.Lerp(_alphaAtual, alphaAlvo, Time.deltaTime * velocidadeFade);
        AplicarAlphaVisual(_alphaAtual);
    }

    private void CalcularGeometria()
    {
        float fatorTamanho = 1f - (Mathf.Clamp(reducaoPercentual, 0f, 90f) / 100f);

        if (terrenoAlvo != null && terrenoAlvo.terrainData != null)
        {
            Vector3 tamanho = terrenoAlvo.terrainData.size;
            Vector3 origem = terrenoAlvo.transform.position;

            _larguraUtil = Mathf.Max(10f, tamanho.x * fatorTamanho);
            _comprimentoUtil = Mathf.Max(10f, tamanho.z * fatorTamanho);
            _alturaTotal = tamanho.y + alturaExtraAcimaTerreno + profundidadeAbaixoBase;

            // Centraliza X e Z no meio do Terrain e desloca Y considerando a profundidade abaixo da base
            _centroCaixa = new Vector3(
                origem.x + tamanho.x * 0.5f,
                origem.y - profundidadeAbaixoBase + (_alturaTotal * 0.5f),
                origem.z + tamanho.z * 0.5f
            );
        }
        else
        {
            _larguraUtil = Mathf.Max(10f, tamanhoManual.x * fatorTamanho);
            _comprimentoUtil = Mathf.Max(10f, tamanhoManual.z * fatorTamanho);
            _alturaTotal = tamanhoManual.y + alturaExtraAcimaTerreno + profundidadeAbaixoBase;
            _centroCaixa = transform.position;
        }
    }

    private void ConfigurarMalhaVisual()
    {
        if (redomaVisual == null) return;
        redomaVisual.enabled = exibirRedomaVisual;

        // O Cube padrão da Unity mede 1x1x1, então a escala corresponde exatamente aos metros finais
        redomaVisual.transform.position = _centroCaixa;
        redomaVisual.transform.rotation = Quaternion.identity;
        redomaVisual.transform.localScale = new Vector3(_larguraUtil, _alturaTotal, _comprimentoUtil);

        Collider colVisual = redomaVisual.GetComponent<Collider>();
        if (colVisual != null) Destroy(colVisual);
    }

    private void GerarParedesDeColisao()
    {
        int layerId = LayerMask.NameToLayer(nomeLayerColisao);
        if (layerId < 0)
        {
            layerId = LayerMask.NameToLayer("Ignore Raycast");
        }

        GameObject container = new GameObject("Colisores_RedomaQuadrada");
        container.transform.SetParent(transform, false);
        container.transform.position = _centroCaixa;
        container.layer = layerId;

        float meiaLargura = _larguraUtil * 0.5f;
        float meioComprimento = _comprimentoUtil * 0.5f;
        float meiaEspessura = espessuraParede * 0.5f;

        // Paredes Leste (+X) e Oeste (-X) com sobra nos cantos para vedação total
        CriarParede(container.transform, "Parede_Leste", layerId,
            new Vector3(meiaLargura + meiaEspessura, 0f, 0f),
            new Vector3(espessuraParede, _alturaTotal, _comprimentoUtil + espessuraParede * 2f));

        CriarParede(container.transform, "Parede_Oeste", layerId,
            new Vector3(-meiaLargura - meiaEspessura, 0f, 0f),
            new Vector3(espessuraParede, _alturaTotal, _comprimentoUtil + espessuraParede * 2f));

        // Paredes Norte (+Z) e Sul (-Z)
        CriarParede(container.transform, "Parede_Norte", layerId,
            new Vector3(0f, 0f, meioComprimento + meiaEspessura),
            new Vector3(_larguraUtil + espessuraParede * 2f, _alturaTotal, espessuraParede));

        CriarParede(container.transform, "Parede_Sul", layerId,
            new Vector3(0f, 0f, -meioComprimento - meiaEspessura),
            new Vector3(_larguraUtil + espessuraParede * 2f, _alturaTotal, espessuraParede));

        if (criarTetoFisico)
        {
            CriarParede(container.transform, "Parede_Teto", layerId,
                new Vector3(0f, (_alturaTotal * 0.5f) + meiaEspessura, 0f),
                new Vector3(_larguraUtil + espessuraParede * 2f, espessuraParede, _comprimentoUtil + espessuraParede * 2f));
        }
    }

    private void CriarParede(Transform pai, string nome, int layerId, Vector3 posicaoLocal, Vector3 tamanho)
    {
        GameObject parede = new GameObject(nome);
        parede.transform.SetParent(pai, false);
        parede.layer = layerId;
        parede.transform.localPosition = posicaoLocal;

        BoxCollider box = parede.AddComponent<BoxCollider>();
        box.size = tamanho;
    }

    private void InicializarMaterialFade()
    {
        if (redomaVisual == null) return;

        _propBlock = new MaterialPropertyBlock();

        if (redomaVisual.sharedMaterial != null && redomaVisual.sharedMaterial.HasProperty(BaseColorId))
            _colorPropertyId = BaseColorId;
        else
            _colorPropertyId = LegacyColorId;

        _alphaAtual = usarFadePorProximidade ? alphaMinimoNoCentro : alphaMaximoNaBorda;
        AplicarAlphaVisual(_alphaAtual);
    }

    private void AplicarAlphaVisual(float alpha)
    {
        if (redomaVisual == null || _propBlock == null) return;

        Color cor = corBaseRedoma;
        cor.a = alpha;

        redomaVisual.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(_colorPropertyId, cor);
        redomaVisual.SetPropertyBlock(_propBlock);
    }

    private void OnDrawGizmosSelected()
    {
        CalcularGeometria();

        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.85f);
        Gizmos.DrawWireCube(_centroCaixa, new Vector3(_larguraUtil, _alturaTotal, _comprimentoUtil));
    }
}
