using UnityEngine;

/// <summary>
/// Objeto de teste que implementa IPurifiable para validar o jato purificador.
/// Interpola gradualmente a cor em URP (_BaseColor) até concluir 100% da restauração.
/// </summary>
[RequireComponent(typeof(Renderer))]
public class PurifiableTestObject : MonoBehaviour, IPurifiable
{
    [Header("Configuração de Purificação")]
    [Tooltip("Pontos necessários para atingir 100% (com rate 40/s, 100 leva 2,5 segundos).")]
    [SerializeField] private float maxPurificationPoints = 100f;

    [Header("Feedback Visual (URP)")]
    [SerializeField] private Color pollutedColor = new Color(0.28f, 0.18f, 0.24f, 1f);
    [SerializeField] private Color purifiedColor = new Color(0.22f, 0.85f, 0.45f, 1f);

    public float PurificationProgress => Mathf.Clamp01(_currentPoints / Mathf.Max(maxPurificationPoints, 0.01f));
    public bool IsPurified { get; private set; }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    private float _currentPoints;
    private Renderer _renderer;
    private MaterialPropertyBlock _propBlock;
    private int _colorPropertyId;

    private void Awake()
    {
        _renderer = GetComponent<Renderer>();
        _propBlock = new MaterialPropertyBlock();

        // Detecta automaticamente a propriedade de cor do shader URP Lit (_BaseColor)
        if (_renderer.sharedMaterial != null && _renderer.sharedMaterial.HasProperty(BaseColorId))
        {
            _colorPropertyId = BaseColorId;
        }
        else
        {
            _colorPropertyId = LegacyColorId;
        }

        ApplyVisualProgress();
    }

    public void Purify(float amount, Vector3 hitPoint)
    {
        if (IsPurified || amount <= 0f) return;

        _currentPoints = Mathf.Min(_currentPoints + amount, maxPurificationPoints);
        ApplyVisualProgress();

        if (_currentPoints >= maxPurificationPoints)
        {
            IsPurified = true;
            Debug.Log($"[PurifiableTestObject] '{name}' totalmente purificado!", this);
        }
    }

    private void ApplyVisualProgress()
    {
        if (_renderer == null) return;

        Color currentColor = Color.Lerp(pollutedColor, purifiedColor, PurificationProgress);
        _renderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(_colorPropertyId, currentColor);
        _renderer.SetPropertyBlock(_propBlock);
    }
}