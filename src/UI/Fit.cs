using System;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.UI;

/// <summary>Centre un écran, et le réduit s'il dépasse : sur un petit écran, tout reste visible et à portée de doigt.</summary>
public partial class Fit : Container
{
    private const float Edge = 8, CloseButton = 150;

    /// <summary>Colle l'écran à gauche, à cette distance du bord, au lieu de le centrer.</summary>
    public float? Left { get; init; }
    /// <summary>Laisse libre, au doigt, la place du bouton « Fermer ».</summary>
    public bool Closable { get; init; } = true;

    public Fit() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        float right = Closable && Controls.OnTouch ? CloseButton : Edge, left = Left ?? Edge;
        foreach (Node n in GetChildren())
        {
            if (n is not Control { Visible: true } c || c.IsQueuedForDeletion()) continue;
            Vector2 need = c.GetCombinedMinimumSize();
            float scale = MathF.Min(1, MathF.Min((Size.X - left - right) / need.X, (Size.Y - Edge) / need.Y));
            if (scale <= 0 || float.IsNaN(scale)) continue;
            Vector2 shown = need * scale;
            float x = Left ?? MathF.Max(MathF.Min((Size.X - shown.X) / 2, Size.X - right - shown.X), 0);
            FitChildInRect(c, new Rect2(new Vector2(x, (Size.Y - shown.Y) / 2).Round(), need));
            c.Scale = Vector2.One * scale;
        }
    }
}
