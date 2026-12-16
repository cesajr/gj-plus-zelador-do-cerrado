// ============================================================================
// Copyright (c) 2026 Paulo César Silva Costa Junior. Todos os direitos reservados.
// Projeto: GJ+ Game - Código Proprietário. Uso e distribuição não autorizados proibidos.
// ============================================================================

using StarterAssets;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gerador completo de rio via script (zero assets obrigatórios):
/// cria malha subdividida, material URP transparente, textura seamless, ondas 3D,
/// correnteza, áudio procedural 3D deslizante e integração com ThirdPersonController + PlayerAudioController.
/// Anexe a um Empty GameObject com Scale (1, 1, 1).
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class AguaRio : MonoBehaviour
{
    [Header("Dimensões do Rio (Use estes campos e deixe Scale em 1,1,1)")]
    [Min(2f)] [SerializeField] private float largura = 25f;
    [Min(2f)] [SerializeField] private float comprimento = 120f;
    [Min(0.5f)] [SerializeField] private float profundidadeAgua = 3f;

    [Tooltip("Mais subdivisões deixam as ondas mais suaves (12 x 24 é leve e fluido).")]
    [Range(4, 32)] [SerializeField] private int subdivisoesLargura = 12;
    [Range(4, 64)] [SerializeField] private int subdivisoesComprimento = 24;

    [Header("Visual da Água (Gerado em URP/Lit via Script)")]
    [Tooltip("Opcional: arraste um Material URP Transparent pronto se preferir não gerar em runtime.")]
    [SerializeField] private Material materialOpcional;

    [SerializeField] private Color corAgua = new Color(0.24f, 0.38f, 0.30f, 0.78f);
    [Range(0f, 1f)] [SerializeField] private float brilhoSuperficie = 0.88f;
    [SerializeField] private float metrosPorRepeticaoTextura = 8f;

    [Header("Correnteza e Ondas 3D")]
    [SerializeField] private Vector2 velocidadeCorrenteza = new Vector2(0f, 0.28f);
    [SerializeField] private float alturaOnda = 0.08f;
    [SerializeField] private float velocidadeOnda = 1.9f;
    [SerializeField] private float frequenciaOnda = 0.35f;

    [Header("Áudio 3D do Rio (Procedural se vazio)")]
    [Tooltip("Opcional: deixe vazio para gerar som de correnteza procedural automaticamente.")]
    [SerializeField] private AudioClip audioCorrentezaOpcional;
    [Range(0f, 1f)] [SerializeField] private float volumeCorrenteza = 0.55f;
    [SerializeField] private float distanciaMinimaAudio = 6f;
    [SerializeField] private float distanciaMaximaAudio = 45f;

    [Header("Física de Imersão")]
    [Range(0.3f, 1f)]
    [SerializeField] private float multiplicadorVelocidadeNaAgua = 0.65f;

    [Header("Atmosfera Subaquática (Opcional)")]
    [SerializeField] private bool ativarNeblinaAoEntrar = false;
    [SerializeField] private Color corNeblinaSubaquatica = new Color(0.08f, 0.35f, 0.42f, 1f);
    [SerializeField] private float densidadeNeblinaSubaquatica = 0.08f;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    private BoxCollider boxColliderRio;
    private Mesh malhaRio;
    private Vector3[] verticesBase;
    private Vector3[] verticesAnimados;

    private Material instanciaMaterial;
    private Texture2D texturaProcedural;
    private Vector2 deslocamentoUV;

    private AudioSource fonteAudioCorrenteza;
    private AudioClip clipProceduralGerado;
    private Transform alvoOuvinte;

    // Estado do jogador imerso
    private ThirdPersonController playerNaAgua;
    private PlayerAudioController audioPlayerNaAgua;
    private float moveSpeedOriginal;
    private float sprintSpeedOriginal;

    // Estado original da neblina
    private bool neblinaSubaquaticaAtiva;
    private bool neblinaOriginalAtiva;
    private FogMode modoNeblinaOriginal;
    private Color corNeblinaOriginal;
    private float densidadeNeblinaOriginal;

    private void Awake()
    {
        ConfigurarLayerEColisor();
        ConstruirMalhaRio();
        ConstruirMaterialURP();
        ConstruirAudioCorrenteza();
    }

    private void Start()
    {
        ResolverOuvinteAudio();
    }

    private void Update()
    {
        AtualizarCorrenteza();
        AtualizarOndas();
        AtualizarPosicaoAudio();
    }

    private void ConfigurarLayerEColisor()
    {
        int layerWater = LayerMask.NameToLayer("Water");
        if (layerWater >= 0)
            gameObject.layer = layerWater;

        boxColliderRio = GetComponent<BoxCollider>();
        boxColliderRio.isTrigger = true;
        boxColliderRio.size = new Vector3(largura, profundidadeAgua, comprimento);
        boxColliderRio.center = new Vector3(0f, -profundidadeAgua * 0.5f, 0f);
    }

    private void ConstruirMalhaRio()
    {
        MeshFilter filtro = GetComponent<MeshFilter>();
        if (filtro == null) filtro = gameObject.AddComponent<MeshFilter>();

        MeshRenderer renderizador = GetComponent<MeshRenderer>();
        if (renderizador == null) renderizador = gameObject.AddComponent<MeshRenderer>();

        renderizador.shadowCastingMode = ShadowCastingMode.Off;
        renderizador.receiveShadows = true;

        int cols = subdivisoesLargura + 1;
        int linhas = subdivisoesComprimento + 1;

        verticesBase = new Vector3[cols * linhas];
        verticesAnimados = new Vector3[verticesBase.Length];
        Vector2[] uvs = new Vector2[verticesBase.Length];
        int[] triangulos = new int[subdivisoesLargura * subdivisoesComprimento * 6];

        float meiaLargura = largura * 0.5f;
        float meioComprimento = comprimento * 0.5f;

        for (int z = 0; z < linhas; z++)
        {
            float tz = (float)z / subdivisoesComprimento;
            float posZ = Mathf.Lerp(-meioComprimento, meioComprimento, tz);

            for (int x = 0; x < cols; x++)
            {
                float tx = (float)x / subdivisoesLargura;
                float posX = Mathf.Lerp(-meiaLargura, meiaLargura, tx);

                int idx = z * cols + x;
                verticesBase[idx] = new Vector3(posX, 0f, posZ);
                verticesAnimados[idx] = verticesBase[idx];
                uvs[idx] = new Vector2(tx, tz);
            }
        }

        int t = 0;
        for (int z = 0; z < subdivisoesComprimento; z++)
        {
            for (int x = 0; x < subdivisoesLargura; x++)
            {
                int i0 = z * cols + x;
                int i1 = i0 + 1;
                int i2 = i0 + cols;
                int i3 = i2 + 1;

                triangulos[t++] = i0;
                triangulos[t++] = i2;
                triangulos[t++] = i1;

                triangulos[t++] = i1;
                triangulos[t++] = i2;
                triangulos[t++] = i3;
            }
        }

        malhaRio = new Mesh { name = "Malha_AguaRio_Procedural" };
        malhaRio.MarkDynamic();
        malhaRio.vertices = verticesBase;
        malhaRio.uv = uvs;
        malhaRio.triangles = triangulos;
        malhaRio.RecalculateNormals();
        malhaRio.RecalculateBounds();

        filtro.sharedMesh = malhaRio;
    }

    private void ConstruirMaterialURP()
    {
        MeshRenderer renderizador = GetComponent<MeshRenderer>();

        if (materialOpcional != null)
        {
            instanciaMaterial = new Material(materialOpcional);
        }
        else
        {
            Shader shaderUrp = Shader.Find("Universal Render Pipeline/Lit");
            if (shaderUrp == null)
            {
                Debug.LogError($"[{nameof(AguaRio)}] Shader 'Universal Render Pipeline/Lit' não encontrado.", this);
                return;
            }

            instanciaMaterial = new Material(shaderUrp) { name = "Mat_AguaRio_Runtime" };

            // Configura transparência Alpha padrão da URP via código
            instanciaMaterial.SetFloat("_Surface", 1f); // 1 = Transparent
            instanciaMaterial.SetFloat("_Blend", 0f);   // 0 = Alpha
            instanciaMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            instanciaMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            instanciaMaterial.SetFloat("_ZWrite", 0f);
            instanciaMaterial.SetFloat("_Cull", 0f);    // 0 = Render Face Both
            instanciaMaterial.SetOverrideTag("RenderType", "Transparent");
            instanciaMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            instanciaMaterial.renderQueue = (int)RenderQueue.Transparent;
        }

        if (instanciaMaterial.HasProperty(BaseColorId))
            instanciaMaterial.SetColor(BaseColorId, corAgua);

        if (instanciaMaterial.HasProperty(SmoothnessId))
            instanciaMaterial.SetFloat(SmoothnessId, brilhoSuperficie);

        if (instanciaMaterial.HasProperty(BaseMapId))
        {
            if (instanciaMaterial.GetTexture(BaseMapId) == null)
            {
                texturaProcedural = CriarTexturaAguaSeamless(128);
                instanciaMaterial.SetTexture(BaseMapId, texturaProcedural);
            }

            // Mantém as ondas proporcionais independentemente do tamanho do rio
            float passo = Mathf.Max(1f, metrosPorRepeticaoTextura);
            instanciaMaterial.SetTextureScale(BaseMapId, new Vector2(largura / passo, comprimento / passo));
        }

        renderizador.sharedMaterial = instanciaMaterial;
    }

    private void ConstruirAudioCorrenteza()
    {
        GameObject objetoAudio = new GameObject("Audio_Correnteza_Auto");
        objetoAudio.transform.SetParent(transform, false);

        fonteAudioCorrenteza = objetoAudio.AddComponent<AudioSource>();
        fonteAudioCorrenteza.playOnAwake = false;
        fonteAudioCorrenteza.loop = true;
        fonteAudioCorrenteza.volume = volumeCorrenteza;
        fonteAudioCorrenteza.spatialBlend = 1f; // 100% 3D
        fonteAudioCorrenteza.rolloffMode = AudioRolloffMode.Linear;
        fonteAudioCorrenteza.minDistance = distanciaMinimaAudio;
        fonteAudioCorrenteza.maxDistance = distanciaMaximaAudio;

        if (audioCorrentezaOpcional != null)
        {
            fonteAudioCorrenteza.clip = audioCorrentezaOpcional;
        }
        else
        {
            clipProceduralGerado = CriarAudioRioProcedural(4f, 22050);
            fonteAudioCorrenteza.clip = clipProceduralGerado;
        }

        fonteAudioCorrenteza.Play();
    }

    private void AtualizarCorrenteza()
    {
        if (instanciaMaterial == null || !instanciaMaterial.HasProperty(BaseMapId))
            return;

        deslocamentoUV.x = Mathf.Repeat(deslocamentoUV.x + velocidadeCorrenteza.x * Time.deltaTime, 1f);
        deslocamentoUV.y = Mathf.Repeat(deslocamentoUV.y + velocidadeCorrenteza.y * Time.deltaTime, 1f);
        instanciaMaterial.SetTextureOffset(BaseMapId, deslocamentoUV);
    }

    private void AtualizarOndas()
    {
        if (malhaRio == null || alturaOnda <= 0.0001f)
            return;

        float tempo = Time.time * velocidadeOnda;

        for (int i = 0; i < verticesBase.Length; i++)
        {
            Vector3 v = verticesBase[i];
            float onda1 = Mathf.Sin(v.x * frequenciaOnda + tempo);
            float onda2 = Mathf.Cos(v.z * frequenciaOnda * 0.75f - tempo * 1.3f);

            v.y = (onda1 + onda2) * 0.5f * alturaOnda;
            verticesAnimados[i] = v;
        }

        malhaRio.vertices = verticesAnimados;
        malhaRio.RecalculateNormals();
    }

    private void AtualizarPosicaoAudio()
    {
        if (fonteAudioCorrenteza == null || boxColliderRio == null)
            return;

        if (alvoOuvinte == null)
        {
            ResolverOuvinteAudio();
            if (alvoOuvinte == null) return;
        }

        // Desliza o único AudioSource 3D pelo ponto da margem mais próximo da câmera
        fonteAudioCorrenteza.transform.position = boxColliderRio.ClosestPoint(alvoOuvinte.position);
    }

    private void ResolverOuvinteAudio()
    {
        AudioListener listener = FindFirstObjectByType<AudioListener>();
        if (listener != null)
            alvoOuvinte = listener.transform;
        else if (Camera.main != null)
            alvoOuvinte = Camera.main.transform;
    }

    private Texture2D CriarTexturaAguaSeamless(int tamanho)
    {
        Texture2D tex = new Texture2D(tamanho, tamanho, TextureFormat.RGBA32, true)
        {
            name = "Tex_AguaRio_Procedural",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };

        Color[] pixels = new Color[tamanho * tamanho];
        float doisPi = Mathf.PI * 2f;

        for (int y = 0; y < tamanho; y++)
        {
            float v = (float)y / tamanho;
            for (int x = 0; x < tamanho; x++)
            {
                float u = (float)x / tamanho;
                float n = Mathf.Sin((u * 3f + v * 2f) * doisPi)
                        + Mathf.Cos((u * 2f - v * 5f) * doisPi)
                        + Mathf.Sin((u * 6f + v * 4f) * doisPi) * 0.5f;

                float brilho = Mathf.Lerp(0.70f, 1.0f, (n / 2.5f) * 0.5f + 0.5f);
                pixels[y * tamanho + x] = new Color(brilho, brilho, brilho, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    /// <summary>
    /// Sintetiza um loop contínuo de água corrente usando ruído filtrado em duas bandas
    /// (corpo grave do rio + marulho suave) com crossfade perfeito nas pontas.
    /// </summary>
    private AudioClip CriarAudioRioProcedural(float duracaoSegundos, int sampleRate)
    {
        int totalSamples = Mathf.RoundToInt(duracaoSegundos * sampleRate);
        int fadeSamples = Mathf.Min(totalSamples / 6, sampleRate / 3);

        float[] buffer = new float[totalSamples];
        float[] caudaExtra = new float[fadeSamples];

        System.Random rng = new System.Random(2026);
        float lpGrave1 = 0f, lpGrave2 = 0f, lpMarulho = 0f;

        // Aquece os filtros antes de gravar o primeiro sample
        for (int i = 0; i < 400; i++)
        {
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lpGrave1 += 0.08f * (w - lpGrave1);
            lpGrave2 += 0.05f * (lpGrave1 - lpGrave2);
            lpMarulho += 0.24f * (w - lpMarulho);
        }

        float doisPi = Mathf.PI * 2f;

        for (int i = 0; i < totalSamples + fadeSamples; i++)
        {
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Corpo grave contínuo da correnteza
            lpGrave1 += 0.08f * (w - lpGrave1);
            lpGrave2 += 0.05f * (lpGrave1 - lpGrave2);

            // Faixa média suave simulando água batendo nas pedras/margem
            lpMarulho += 0.24f * (w - lpMarulho);
            float marulho = lpMarulho - lpGrave1;

            float ciclo = (float)(i % totalSamples) / totalSamples;
            float modulacao = 0.78f
                + 0.14f * Mathf.Sin(ciclo * doisPi * 2f)
                + 0.08f * Mathf.Cos(ciclo * doisPi * 5f);

            float amostra = Mathf.Clamp((lpGrave2 * 2.2f + marulho * 0.42f) * modulacao, -0.8f, 0.8f);

            if (i < totalSamples)
                buffer[i] = amostra;
            else
                caudaExtra[i - totalSamples] = amostra;
        }

        // Crossfade sem estalo entre o final e o início do loop
        for (int i = 0; i < fadeSamples; i++)
        {
            float fator = (float)i / fadeSamples;
            buffer[i] = Mathf.Lerp(caudaExtra[i], buffer[i], fator);
        }

        AudioClip clip = AudioClip.Create("SFX_RioProcedural", totalSamples, 1, sampleRate, false);
        clip.SetData(buffer, 0);
        return clip;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (playerNaAgua != null) return;

        ThirdPersonController player = other.GetComponentInParent<ThirdPersonController>();
        if (player == null) return;

        playerNaAgua = player;
        moveSpeedOriginal = player.MoveSpeed;
        sprintSpeedOriginal = player.SprintSpeed;

        player.MoveSpeed = moveSpeedOriginal * multiplicadorVelocidadeNaAgua;
        player.SprintSpeed = sprintSpeedOriginal * multiplicadorVelocidadeNaAgua;

        audioPlayerNaAgua = player.GetComponentInChildren<PlayerAudioController>();
        if (audioPlayerNaAgua != null)
            audioPlayerNaAgua.DefinirNaAgua(true);

        if (ativarNeblinaAoEntrar)
            AtivarEfeitoSubaquatico();
    }

    private void OnTriggerExit(Collider other)
    {
        if (playerNaAgua == null) return;

        ThirdPersonController player = other.GetComponentInParent<ThirdPersonController>();
        if (player == playerNaAgua)
            RestaurarEstadoCompleto();
    }

    private void OnDisable()
    {
        RestaurarEstadoCompleto();
    }

    private void OnDestroy()
    {
        if (malhaRio != null) Destroy(malhaRio);
        if (instanciaMaterial != null) Destroy(instanciaMaterial);
        if (texturaProcedural != null) Destroy(texturaProcedural);
        if (clipProceduralGerado != null) Destroy(clipProceduralGerado);
    }

    private void RestaurarEstadoCompleto()
    {
        if (playerNaAgua != null)
        {
            playerNaAgua.MoveSpeed = moveSpeedOriginal;
            playerNaAgua.SprintSpeed = sprintSpeedOriginal;
            playerNaAgua = null;
        }

        if (audioPlayerNaAgua != null)
        {
            audioPlayerNaAgua.DefinirNaAgua(false);
            audioPlayerNaAgua = null;
        }

        if (neblinaSubaquaticaAtiva)
            RestaurarAmbienteExterno();
    }

    private void AtivarEfeitoSubaquatico()
    {
        if (neblinaSubaquaticaAtiva) return;

        neblinaOriginalAtiva = RenderSettings.fog;
        modoNeblinaOriginal = RenderSettings.fogMode;
        corNeblinaOriginal = RenderSettings.fogColor;
        densidadeNeblinaOriginal = RenderSettings.fogDensity;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = corNeblinaSubaquatica;
        RenderSettings.fogDensity = densidadeNeblinaSubaquatica;

        neblinaSubaquaticaAtiva = true;
    }

    private void RestaurarAmbienteExterno()
    {
        RenderSettings.fog = neblinaOriginalAtiva;
        RenderSettings.fogMode = modoNeblinaOriginal;
        RenderSettings.fogColor = corNeblinaOriginal;
        RenderSettings.fogDensity = densidadeNeblinaOriginal;

        neblinaSubaquaticaAtiva = false;
    }

    private void OnDrawGizmos()
    {
        // Mostra exatamente o tamanho e o nível do rio na Scene View antes mesmo de dar Play
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(0.15f, 0.75f, 0.95f, 0.28f);
        Gizmos.DrawCube(Vector3.zero, new Vector3(largura, 0.05f, comprimento));

        Gizmos.color = new Color(0.15f, 0.85f, 1f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(0f, -profundidadeAgua * 0.5f, 0f), new Vector3(largura, profundidadeAgua, comprimento));
    }
}