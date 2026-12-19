using UnityEngine;

/// <summary>
/// Твёрдые стенки-коллайдеры по краям игрового столба зон, чтобы игрок (и рыбы) не
/// уплывали за пределы. Обычно создаётся и настраивается автоматически из ZoneManager:
/// левая/правая стенки — на всю глубину столба, верх/низ стартовой зоны — это барьеры
/// (ZoneBarrier), поэтому их здесь по умолчанию нет.
///
/// Отдельные стороны можно открыть в рантайме через OpenSide()/SetSide().
/// </summary>
public class ZoneWalls : MonoBehaviour
{
    public enum Side { Top, Bottom, Left, Right }

    [Header("Прямоугольник (мир)")]
    public Vector2 center = Vector2.zero;
    public Vector2 size = new Vector2(60f, 200f);
    [Tooltip("Толщина стенок.")]
    public float thickness = 1.5f;

    [Header("Какие стороны закрыты")]
    public bool top = false;
    public bool bottom = false;
    public bool left = true;
    public bool right = true;

    [Tooltip("Показывать стенки серым спрайтом (греybox). Иначе — невидимые коллайдеры.")]
    public bool showWalls = true;
    public Color wallColor = new Color(0.18f, 0.2f, 0.24f, 1f);

    private readonly GameObject[] walls = new GameObject[4];
    private static Sprite squareSprite;

    void Start()
    {
        // если ZoneManager уже собрал нас в своём Start() — второй раз не трогаем
        bool anyBuilt = false;
        foreach (var w in walls)
            if (w != null) anyBuilt = true;
        if (!anyBuilt)
            Rebuild();
    }

    /// <summary>Пересобрать все стенки по текущим настройкам.</summary>
    public void Rebuild()
    {
        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i] != null) Destroy(walls[i]);
            walls[i] = null;
        }

        Vector2 h = size * 0.5f;
        float t = Mathf.Max(0.05f, thickness);

        if (top)    Make(Side.Top,    center + new Vector2(0f,  h.y), new Vector2(size.x + t * 2f, t));
        if (bottom) Make(Side.Bottom, center + new Vector2(0f, -h.y), new Vector2(size.x + t * 2f, t));
        if (left)   Make(Side.Left,   center + new Vector2(-h.x, 0f), new Vector2(t, size.y + t * 2f));
        if (right)  Make(Side.Right,  center + new Vector2( h.x, 0f), new Vector2(t, size.y + t * 2f));
    }

    /// <summary>Открыть сторону (убрать стенку). Напр. дно, когда открылся первый барьер.</summary>
    public void OpenSide(Side side) => SetSide(side, false);

    public void SetSide(Side side, bool closed)
    {
        var go = walls[(int)side];
        if (go != null)
            go.SetActive(closed);
    }

    private void Make(Side side, Vector2 pos, Vector2 wsize)
    {
        var go = new GameObject($"Wall_{side}");
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(wsize.x, wsize.y, 1f);

        var col = go.AddComponent<BoxCollider2D>();
        col.size = Vector2.one;

        if (showWalls)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetSquareSprite();
            sr.color = wallColor;
            sr.sortingOrder = -5;
        }

        walls[(int)side] = go;
    }

    private static Sprite GetSquareSprite()
    {
        if (squareSprite != null)
            return squareSprite;

        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return squareSprite;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.6f, 0.7f, 0.8f);
        Gizmos.DrawWireCube(center, size);
    }
}
