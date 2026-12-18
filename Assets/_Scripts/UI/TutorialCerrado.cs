using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>Orientação contextual, sem alterar os sistemas de movimento e purificação.</summary>
public class TutorialCerrado : MonoBehaviour
{
    [SerializeField] private PlayerPurifierUnlock jogador;
    [SerializeField] private ColetavelPurificador coletavel;
    [SerializeField] private ManchaPoluicao[] manchasDaFase;
    private Canvas _canvas;
    private TMP_Text _titulo, _instrucoes, _marcador, _atalhos;
    private RectTransform _painelRect;
    private RectTransform _marcadorRect;
    private bool _primeiraLimpeza;
    private bool _ajudaExpandida = true;
    private float _tempoColeta;
    private bool _concluida;
    private GameObject _painelColeta;
    private TMP_Text _textoColeta;

    private void OnEnable()
    {
        PlayerPurifierUnlock.OnPurificadorDesbloqueado += AoColetar;
        ManchaPoluicao.OnManchaEliminada += AoLimpar;
    }

    private void OnDisable()
    {
        PlayerPurifierUnlock.OnPurificadorDesbloqueado -= AoColetar;
        ManchaPoluicao.OnManchaEliminada -= AoLimpar;
    }

    private void Start()
    {
        if (jogador == null) jogador = FindAnyObjectByType<PlayerPurifierUnlock>();
        if (coletavel == null) coletavel = FindAnyObjectByType<ColetavelPurificador>();
        var root = new GameObject("Tutorial_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        _canvas = root.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 20;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var painel = new GameObject("Guia", typeof(RectTransform), typeof(Image));
        painel.transform.SetParent(root.transform, false);
        var rect = painel.GetComponent<RectTransform>();
        _painelRect = rect;
        // A vida ocupa o canto inferior esquerdo; o guia usa o canto direito.
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
        rect.anchoredPosition = new Vector2(-28, 28);
        rect.sizeDelta = new Vector2(560, 260);
        var fundo = painel.GetComponent<Image>();
        fundo.color = new Color(0.025f, 0.07f, 0.055f, 0.90f);
        fundo.raycastTarget = false;
        _titulo = CriarTexto("Etapa", rect, 25, new Color(0.65f, 0.95f, 0.63f));
        AjustarTexto(_titulo.rectTransform, new Vector2(20, -16), new Vector2(520, 42));
        _titulo.enableAutoSizing = true;
        _titulo.fontSizeMin = 20;
        _titulo.fontSizeMax = 25;
        _titulo.fontStyle = FontStyles.Bold;
        _instrucoes = CriarTexto("Instrucoes", rect, 22, Color.white);
        AjustarTexto(_instrucoes.rectTransform, new Vector2(20, -64), new Vector2(520, 146));
        _atalhos = CriarTexto("Atalhos", rect, 19, new Color(0.76f, 0.83f, 0.79f));
        _atalhos.rectTransform.anchorMin = _atalhos.rectTransform.anchorMax = new Vector2(0, 0);
        _atalhos.rectTransform.pivot = Vector2.zero;
        _atalhos.rectTransform.anchoredPosition = new Vector2(20, 14);
        _atalhos.rectTransform.sizeDelta = new Vector2(520, 28);
        _marcador = CriarTexto("LocalizarPurificador", root.transform, 23, new Color(0.7f, 1f, 0.8f));
        _marcador.alignment = TextAlignmentOptions.Center;
        _marcadorRect = _marcador.rectTransform;
        _marcadorRect.sizeDelta = new Vector2(390, 70);
        _marcador.fontStyle = FontStyles.Bold;
        // contorno escuro pra ler contra o ceu
        _marcador.outlineWidth = 0.25f;
        _marcador.outlineColor = new Color32(5, 18, 14, 255);

        _painelColeta = new GameObject("Interacao_Purificador", typeof(RectTransform), typeof(Image));
        _painelColeta.transform.SetParent(root.transform, false);
        var coletaRect = _painelColeta.GetComponent<RectTransform>();
        coletaRect.anchorMin = coletaRect.anchorMax = new Vector2(0.5f, 0.32f);
        coletaRect.sizeDelta = new Vector2(480, 100);
        var coletaFundo = _painelColeta.GetComponent<Image>();
        coletaFundo.color = new Color(0.025f, 0.07f, 0.055f, 0.96f);
        coletaFundo.raycastTarget = false;
        _textoColeta = CriarTexto("Acao", coletaRect, 25, Color.white);
        _textoColeta.alignment = TextAlignmentOptions.Center;
        _textoColeta.rectTransform.anchorMin = Vector2.zero;
        _textoColeta.rectTransform.anchorMax = Vector2.one;
        _textoColeta.rectTransform.offsetMin = new Vector2(12, 8);
        _textoColeta.rectTransform.offsetMax = new Vector2(-12, -8);
        _painelColeta.SetActive(false);
    }

    private static TMP_Text CriarTexto(string nome, Transform pai, float tamanho, Color cor)
    {
        var go = new GameObject(nome, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(pai, false);
        var texto = go.GetComponent<TextMeshProUGUI>();
        texto.font = TMP_Settings.defaultFontAsset;
        texto.fontSize = tamanho;
        texto.color = cor;
        texto.raycastTarget = false;
        return texto;
    }

    private static void AjustarTexto(RectTransform rect, Vector2 posicao, Vector2 tamanho)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = posicao;
        rect.sizeDelta = tamanho;
    }

    private void AoColetar() { _tempoColeta = Time.time; }
    private void AoLimpar(ManchaPoluicao mancha)
    {
        _primeiraLimpeza = true;
        if (manchasDaFase == null || manchasDaFase.Length == 0) return;
        _concluida = true;
        foreach (var alvo in manchasDaFase)
            if (alvo != null && !alvo.IsPurified) _concluida = false;
    }

    private void Update()
    {
        if (_canvas == null || jogador == null) return;
        _canvas.enabled = Time.timeScale > 0f;
        if (!_canvas.enabled) return;
        if (!_concluida && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            _ajudaExpandida = !_ajudaExpandida;
        AtualizarPainel();
        AtualizarColeta();

        if (_concluida)
        {
            _titulo.text = "ÁREA RECUPERADA!";
            _instrucoes.text = "Você eliminou todos os focos de poluição.\nO Cerrado respira melhor com a sua ajuda!\n<b>R</b> jogar novamente  •  <b>Enter</b> menu";
            _marcador.gameObject.SetActive(false);
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            else if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
                SceneManager.LoadScene("00_MenuPrincipal");
            return;
        }
        if (!jogador.PossuiPurificador)
        {
            _titulo.text = "1 / ENCONTRE O PURIFICADOR";
            _instrucoes.text = "<b>W A S D</b> mover  •  <b>Mouse</b> olhar\n<b>Shift</b> correr  •  <b>Espaço</b> pular\nSiga o marcador até a arma.\nQuando aparecer o aviso, aperte <b>E</b>.";
        }
        else if (!_primeiraLimpeza)
        {
            _titulo.text = Time.time - _tempoColeta < 4f ? "PURIFICADOR EQUIPADO!" : "2 / LIMPE UMA MANCHA";
            _instrucoes.text = "<b>Botão direito</b> mirar\nAponte o centro da mira para a mancha.\nSegure o <b>botão esquerdo</b> até ela sumir.\nAproxime-se sem pisar na poluição!";
        }
        else
        {
            _titulo.text = "BOA! CONTINUE A LIMPEZA";
            _instrucoes.text = "Siga o marcador até os próximos focos.\nLimpe todos para recuperar esta área.\n<b>V</b> trocar câmera  •  <b>Q</b> trocar ombro\nA poluição causa dano: mantenha distância.";
        }
        AtualizarMarcador();
    }

    private void AtualizarPainel()
    {
        bool expandido = _ajudaExpandida || _concluida;
        _instrucoes.gameObject.SetActive(expandido);
        _painelRect.sizeDelta = new Vector2(560, expandido ? 260 : 108);
        _atalhos.text = _concluida ? "<b>Esc</b> pausar" :
            (expandido ? "<b>H</b> recolher ajuda" : "<b>H</b> mostrar ajuda") + "  •  <b>Esc</b> pausar";
    }

    private void AtualizarColeta()
    {
        bool perto = !jogador.PossuiPurificador && coletavel != null &&
            Vector3.Distance(jogador.transform.position, coletavel.transform.position) <= 4f;
        bool equipado = jogador.PossuiPurificador && Time.time - _tempoColeta < 3f;
        _painelColeta.SetActive(perto || equipado);
        if (equipado)
            _textoColeta.text = "<color=#A6F2A1><b>PURIFICADOR EQUIPADO</b></color>\n<size=20>Segure o botão esquerdo para limpar</size>";
        else if (perto)
            _textoColeta.text = coletavel.JogadorNoAlcance
                ? "<color=#A6F2A1><b>[ E ]</b></color>  PEGAR PURIFICADOR\n<size=20>Pressione uma vez para equipar</size>"
                : "<b>PURIFICADOR</b>\n<size=20>Aproxime-se para pegar</size>";
    }

    private void AtualizarMarcador()
    {
        Transform alvo = null;
        bool buscarArma = !jogador.PossuiPurificador;
        if (buscarArma && coletavel != null) alvo = coletavel.transform;
        else if (manchasDaFase != null)
        {
            float menor = float.PositiveInfinity;
            foreach (var mancha in manchasDaFase)
            {
                if (mancha == null || mancha.IsPurified) continue;
                float d = (mancha.transform.position - jogador.transform.position).sqrMagnitude;
                if (d < menor) { menor = d; alvo = mancha.transform; }
            }
        }
        bool mostrar = alvo != null && Camera.main != null;
        _marcador.gameObject.SetActive(mostrar);
        if (!mostrar) return;
        float distancia = Vector3.Distance(jogador.transform.position, alvo.position);
        Vector3 tela = Camera.main.WorldToViewportPoint(alvo.position + Vector3.up * 1.2f);
        bool atras = tela.z <= 0;
        if (atras) tela.x = tela.x > 0.5f ? 0.12f : 0.88f;
        tela.x = Mathf.Clamp(tela.x, 0.12f, 0.88f);
        tela.y = Mathf.Clamp(atras ? 0.55f : tela.y, 0.3f, 0.8f);
        _marcadorRect.anchorMin = _marcadorRect.anchorMax = new Vector2(tela.x, tela.y);
        _marcadorRect.anchoredPosition = Vector2.zero;
        string nome = buscarArma ? "PURIFICADOR" : "FOCO DE POLUIÇÃO";
        _marcador.text = buscarArma && coletavel.JogadorNoAlcance
            ? "[ E ] PEGAR PURIFICADOR"
            : (atras ? "Vire-se • " + nome : nome) + $"\n{distancia:0} m";
    }
}
