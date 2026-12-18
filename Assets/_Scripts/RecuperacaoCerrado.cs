using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// quando limpa todas as manchas o chao e a grama ficam verdes
// se cria sozinho, nao precisa por nada na cena
public class RecuperacaoCerrado : MonoBehaviour
{
    // mexe aqui se o verde ficar estranho
    private static readonly Vector3 multiplicaCor = new Vector3(0.7f, 1.3f, 0.55f);
    private static readonly Vector3 somaVerde = new Vector3(0f, 0.14f, 0.01f);
    private static readonly Color corGramaSaudavel = new Color(0.35f, 0.75f, 0.2f, 1f);
    private static readonly Color corGramaSeca = new Color(0.55f, 0.8f, 0.3f, 1f);
    private const float Duracao = 5f;

    private struct CamadaOriginal { public TerrainLayer camada; public Vector4 min, max; }
    private readonly List<CamadaOriginal> _camadas = new List<CamadaOriginal>();
    private Terrain _terrain;
    private TerrainData _dadosGrama;
    private DetailPrototype[] _gramaOriginal;
    private int _restantes;
    private bool _temManchas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Criar()
    {
        var go = new GameObject("RecuperacaoCerrado");
        DontDestroyOnLoad(go);
        go.AddComponent<RecuperacaoCerrado>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += AoCarregarCena;
        ManchaPoluicao.OnManchaEliminada += AoLimpar;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        ManchaPoluicao.OnManchaEliminada -= AoLimpar;
    }

    // as camadas do terrain sao assets, entao volta tudo ao original
    // senao o verde ficaria salvo no projeto
    private void OnDestroy() { Restaurar(); }

    private void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        StopAllCoroutines();
        Restaurar();
        _terrain = Terrain.activeTerrain;
        if (_terrain != null)
        {
            // billboard das arvores fica azul no urp, entao deixa o modelo 3d ate mais longe
            _terrain.treeBillboardDistance = 600f;
            _terrain.treeMaximumFullLODCount = 1000;
        }
        _restantes = FindObjectsByType<ManchaPoluicao>(FindObjectsSortMode.None).Length;
        _temManchas = _restantes > 0 && _terrain != null;
    }

    private void AoLimpar(ManchaPoluicao mancha)
    {
        _restantes--;
        if (_temManchas && _restantes <= 0)
        {
            _temManchas = false;
            StartCoroutine(Esverdear());
        }
    }

    private IEnumerator Esverdear()
    {
        var dados = _terrain.terrainData;
        _camadas.Clear();
        foreach (var camada in dados.terrainLayers)
        {
            if (camada == null) continue;
            _camadas.Add(new CamadaOriginal { camada = camada, min = camada.diffuseRemapMin, max = camada.diffuseRemapMax });
        }

        // a grama atualiza a cada 2% (mexer todo frame nos detalhes pesa)
        _dadosGrama = dados;
        _gramaOriginal = dados.detailPrototypes;
        var nova = dados.detailPrototypes;
        float proximaGrama = 0f;

        for (float tempo = 0f; tempo < 1f; tempo += Time.unscaledDeltaTime / Duracao)
        {
            // easing suave no comeco e no fim
            float t = Mathf.SmoothStep(0f, 1f, tempo);
            Aplicar(t);
            if (tempo >= proximaGrama)
            {
                proximaGrama += 0.02f;
                for (int i = 0; i < nova.Length; i++)
                {
                    nova[i].healthyColor = Color.Lerp(_gramaOriginal[i].healthyColor, corGramaSaudavel, t);
                    nova[i].dryColor = Color.Lerp(_gramaOriginal[i].dryColor, corGramaSeca, t);
                }
                dados.detailPrototypes = nova;
            }
            yield return null;
        }
        Aplicar(1f);
        for (int i = 0; i < nova.Length; i++)
        {
            nova[i].healthyColor = corGramaSaudavel;
            nova[i].dryColor = corGramaSeca;
        }
        dados.detailPrototypes = nova;
    }

    private void Aplicar(float t)
    {
        foreach (var c in _camadas)
        {
            Vector4 max = c.max;
            max.x *= Mathf.Lerp(1f, multiplicaCor.x, t);
            max.y *= Mathf.Lerp(1f, multiplicaCor.y, t);
            max.z *= Mathf.Lerp(1f, multiplicaCor.z, t);
            Vector4 min = c.min + new Vector4(somaVerde.x, somaVerde.y, somaVerde.z, 0f) * t;
            c.camada.diffuseRemapMax = max;
            c.camada.diffuseRemapMin = min;
        }
    }

    private void Restaurar()
    {
        foreach (var c in _camadas)
        {
            if (c.camada == null) continue;
            c.camada.diffuseRemapMin = c.min;
            c.camada.diffuseRemapMax = c.max;
        }
        _camadas.Clear();
        if (_gramaOriginal != null && _dadosGrama != null)
            _dadosGrama.detailPrototypes = _gramaOriginal;
        _gramaOriginal = null;
    }
}
