using System;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.UI;

/// <summary>Icône d'un sort, dessinée au trait dans la couleur de son élément.</summary>
public partial class SpellView : Control
{
    private Element _element = Element.None;
    private bool _ready = true;
    private string _key = "";
    public string Key { get => _key; set { _key = value; QueueRedraw(); } }

    public SpellView() { }
    public SpellView(int size) => CustomMinimumSize = new Vector2(size, size);

    public void Show(Element e, bool ready = true)
    {
        if (e == _element && ready == _ready) return;
        (_element, _ready) = (e, ready);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float s = Size.X;
        Vector2 c = Size / 2;
        Color tint = _element.Tint();
        if (!_ready) tint = tint.Lerp(UiKit.Line, 0.7f);
        DrawStyleBox(UiKit.Box(new Color(UiKit.Ink, 0.85f), tint.Darkened(0.2f)), new Rect2(Vector2.Zero, Size));
        DrawCircle(c, s * 0.37f, new Color(tint, 0.16f));
        Vector2 P(float x, float y) => c + new Vector2(x, y) * s * 0.36f;
        switch (_element)
        {
            case Element.Fire:
                DrawColoredPolygon([P(0.05f, -0.95f), P(0.42f, -0.4f), P(0.5f, -0.05f), P(0.68f, -0.25f), P(0.72f, 0.3f), P(0.4f, 0.78f), P(0, 0.9f), P(-0.4f, 0.78f), P(-0.7f, 0.35f), P(-0.6f, -0.1f), P(-0.25f, -0.4f)], tint);
                DrawColoredPolygon([P(0.02f, -0.1f), P(0.32f, 0.35f), P(0.22f, 0.7f), P(0, 0.8f), P(-0.25f, 0.7f), P(-0.32f, 0.35f)], tint.Lightened(0.6f));
                break;
            case Element.Water:
                for (int i = 0; i < 6; i++)
                {
                    Vector2 d = Vector2.FromAngle(i * MathF.Tau / 6 + MathF.PI / 6), n = d.Orthogonal();
                    DrawLine(c, c + d * s * 0.33f, tint, 3, true);
                    foreach (float side in new[] { -1f, 1f }) DrawLine(c + d * s * 0.2f, c + d * s * 0.28f + n * side * s * 0.08f, tint.Lightened(0.3f), 2.5f, true);
                }
                break;
            case Element.Earth:
                DrawColoredPolygon([P(-0.95f, 0.75f), P(-0.62f, -0.15f), P(-0.3f, 0.75f)], tint.Darkened(0.25f));
                DrawColoredPolygon([P(0.3f, 0.75f), P(0.66f, -0.35f), P(0.95f, 0.75f)], tint.Darkened(0.15f));
                DrawColoredPolygon([P(-0.45f, 0.75f), P(0.02f, -0.9f), P(0.45f, 0.75f)], tint);
                break;
            case Element.Air:
                DrawColoredPolygon([P(0.25f, -0.95f), P(-0.5f, 0.12f), P(-0.05f, 0.12f)], tint);
                DrawColoredPolygon([P(-0.25f, 0.95f), P(0.5f, -0.14f), P(0.02f, -0.14f)], tint.Lightened(0.35f));
                break;
        }
        if (Key != "") DrawString(UiKit.Bold, new Vector2(5, 15), Key, HorizontalAlignment.Left, -1, 12, UiKit.Muted);
    }
}
