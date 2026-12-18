using UnityEngine;
using UnityEngine.SceneManagement;

// sfx e musica do jogo. os audios ficam em Resources/Audio
// se cria sozinho quando o jogo abre, nao precisa por nada na cena
public class SfxJogo : MonoBehaviour
{
    private AudioSource _sfx, _jato, _musica, _dissolveSrc;
    private AudioClip _tiro, _jatoLoop, _purificacao, _dissolve, _equipa, _menu, _triste, _feliz;
    private PurifierEmitter _emitter;
    private int _restantes;
    private bool _temManchas;
    private float _ultimoHit;
    private const float VolumeDissolve = 0.25f; // baixo pq e loop

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Criar()
    {
        var go = new GameObject("SfxJogo");
        DontDestroyOnLoad(go);
        go.AddComponent<SfxJogo>();
    }

    private void Awake()
    {
        _sfx = gameObject.AddComponent<AudioSource>();
        _jato = gameObject.AddComponent<AudioSource>();
        _musica = gameObject.AddComponent<AudioSource>();
        _dissolveSrc = gameObject.AddComponent<AudioSource>();
        _dissolveSrc.playOnAwake = false;
        _sfx.playOnAwake = _jato.playOnAwake = _musica.playOnAwake = false;

        _tiro = Resources.Load<AudioClip>("Audio/sfx_tiro");
        _jatoLoop = Resources.Load<AudioClip>("Audio/sfx_jato_loop");
        _purificacao = Resources.Load<AudioClip>("Audio/sfx_purificacao");
        _dissolve = Resources.Load<AudioClip>("Audio/sfx_dissolve");
        _equipa = Resources.Load<AudioClip>("Audio/sfx_equipa");
        _menu = Resources.Load<AudioClip>("Audio/musica_menu");
        _triste = Resources.Load<AudioClip>("Audio/musica_triste");
        _feliz = Resources.Load<AudioClip>("Audio/musica_feliz");

        _dissolveSrc.clip = _dissolve;
        _dissolveSrc.loop = true;
        _dissolveSrc.volume = 0f;
        _jato.clip = _jatoLoop;
        _jato.loop = true;
        _musica.volume = 0.6f;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += AoCarregarCena;
        PlayerPurifierUnlock.OnPurificadorDesbloqueado += AoColetar;
        ManchaPoluicao.OnManchaEliminada += AoLimpar;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        PlayerPurifierUnlock.OnPurificadorDesbloqueado -= AoColetar;
        ManchaPoluicao.OnManchaEliminada -= AoLimpar;
    }

    private void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        // troca o emitter da cena nova
        if (_emitter != null)
        {
            _emitter.OnPurifyingStateChanged -= AoPurificar;
            _emitter.OnPurifyingTarget -= AoAcertar;
        }
        _jato.Stop();
        _dissolveSrc.Stop();
        _emitter = FindFirstObjectByType<PurifierEmitter>();
        if (_emitter != null)
        {
            _emitter.OnPurifyingStateChanged += AoPurificar;
            _emitter.OnPurifyingTarget += AoAcertar;
        }

        // conta as manchas pra saber quando acabou a fase
        _restantes = FindObjectsByType<ManchaPoluicao>(FindObjectsSortMode.None).Length;
        _temManchas = _restantes > 0;

        bool menu = cena.name.Contains("Menu");
        TocarMusica(menu ? _menu : _triste, true);
    }

    private void TocarMusica(AudioClip clip, bool loop)
    {
        if (clip == null) return;
        _musica.Stop();
        _musica.clip = clip;
        _musica.loop = loop;
        _musica.Play();
    }

    private void AoPurificar(bool ligado)
    {
        if (ligado)
        {
            if (_tiro != null) _sfx.PlayOneShot(_tiro, 0.35f); // tava alto
            if (_jatoLoop != null) _jato.Play();
        }
        else _jato.Stop();
    }

    // chamado todo frame que o jato acerta uma mancha
    private void AoAcertar(IPurifiable alvo, Vector3 ponto)
    {
        _ultimoHit = Time.time;
    }

    // dissolve toca so enquanto ta acertando, com fade
    private void Update()
    {
        if (_dissolve == null) return;
        bool acertando = Time.time - _ultimoHit < 0.15f;
        float alvo = acertando ? VolumeDissolve : 0f;
        _dissolveSrc.volume = Mathf.MoveTowards(_dissolveSrc.volume, alvo, Time.unscaledDeltaTime * 2f);
        if (acertando && !_dissolveSrc.isPlaying) _dissolveSrc.Play();
        else if (!acertando && _dissolveSrc.isPlaying && _dissolveSrc.volume <= 0.001f) _dissolveSrc.Stop();
    }

    private void AoColetar()
    {
        if (_equipa != null) _sfx.PlayOneShot(_equipa);
    }

    private void AoLimpar(ManchaPoluicao mancha)
    {
        if (_purificacao != null) _sfx.PlayOneShot(_purificacao);

        _restantes--;
        // acabou tudo, troca pra musica feliz
        if (_temManchas && _restantes <= 0)
        {
            _temManchas = false;
            TocarMusica(_feliz, false);
        }
    }
}
