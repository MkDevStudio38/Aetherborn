using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.UI;

/// <summary>Étal d'un marchand : acheter, vendre ou troquer.</summary>
public partial class TradePanel : Control
{
    private enum Tab { Buy, Sell, Swap, Mend }

    private Player _player = null!;
    private GameEvents _events = null!;
    private Stall? _stall;
    private Tab _tab;
    private Label _who = null!, _greeting = null!, _gold = null!, _purse = null!, _notice = null!;
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private readonly Dictionary<Tab, Button> _tabs = [];

    /// <summary>Combien de savoirs ce marchand peut encore enseigner, et comment l'écouter.</summary>
    public Func<Stall, int> Lessons { get; set; } = _ => 0;
    public Action<Stall> Learn { get; set; } = _ => { };
    private Button _learn = null!;

    public void Setup(Player player, GameEvents events)
    {
        (_player, _events) = (player, events);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.45f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var page = UiKit.Column(12);
        page.CustomMinimumSize = new Vector2(660, 0);
        _greeting = UiKit.Label("", 17, UiKit.Muted);
        _greeting.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _greeting.CustomMinimumSize = new Vector2(640, 0);
        var purses = UiKit.Row(8);
        var gap = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        purses.With(CoinIcon(26), _gold = UiKit.Label("", 19, UiKit.Gold, false, true), gap, _purse = UiKit.Label("", 16, UiKit.Muted), _learn = UiKit.Button("", () => Learn(_stall!)));
        var tabs = UiKit.Row(8);
        foreach ((Tab tab, string text) in new[] { (Tab.Buy, "Acheter"), (Tab.Sell, "Vendre"), (Tab.Swap, "Troquer"), (Tab.Mend, "Réparer") })
        {
            Button b = UiKit.Button(text, () => Choose(tab));
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.ToggleMode = true;
            tabs.AddChild(_tabs[tab] = b);
        }
        _list = UiKit.Column(8);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _scroll = new ScrollContainer { CustomMinimumSize = new Vector2(660, 390), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _notice = UiKit.Label(" ", 16, UiKit.Amber);
        page.With(_who = UiKit.Label("", 24, UiKit.Gold, true), _greeting, purses, tabs, _scroll.With(_list), _notice);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(new PanelContainer().With(page)));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    public void Open(Stall stall, Villager who)
    {
        _stall = stall;
        _who.Text = who.Title;
        _greeting.Text = "« " + Gossip.Greeting(stall.Kind, who.Said++) + " »";
        int lessons = Lessons(stall);
        _learn.Visible = lessons > 0;
        _learn.Text = lessons > 1 ? $"Apprendre ({lessons} savoirs)" : "Apprendre un savoir";
        _tabs[Tab.Mend].Visible = stall.Kind == Merchant.Smith;
        Visible = true;
        Choose(Tab.Buy);
    }

    private void Choose(Tab tab)
    {
        _tab = tab;
        foreach ((Tab t, Button b) in _tabs) b.SetPressedNoSignal(t == tab);
        _scroll.ScrollVertical = 0;
        Refresh();
    }

    private void Refresh(string notice = " ")
    {
        if (_stall == null) return;
        _notice.Text = notice;
        int gold = _player.Bag.CountOf(Market.Coin);
        _gold.Text = gold > 1 ? $"{gold} pièces d'or" : $"{gold} pièce d'or";
        _purse.Text = $"Bourse du marchand : {_stall.Purse}";
        foreach (Node row in _list.GetChildren()) { _list.RemoveChild(row); row.QueueFree(); }
        switch (_tab)
        {
            case Tab.Buy:
                foreach ((Ware w, int left) in _stall.Goods)
                {
                    bool rich = gold >= w.Price;
                    _list.AddChild(Row(w.Item, w.Lot, left > 0 ? $"Reste {left}" : "Épuisé, reviens demain", Price(w.Price, rich),
                        Deal("Acheter", left > 0 && rich, () => _stall.Buy(_player.Bag, w), () => _events.OnItemGained(w.Item, w.Lot), w.Item)));
                }
                break;
            case Tab.Sell:
                List<Ware> mine = [.. _player.Bag.Slots.Where(s => s != null).Select(s => s!.Id).Distinct().Where(id => Market.Wants(_stall.Kind, id)).Select(id => Market.Of(id)!)];
                foreach (Ware w in mine)
                {
                    int have = _player.Bag.CountOf(w.Item), price = _stall.Pays(_player.Bag, w);
                    ItemStack? old = _player.Bag.Oldest(w.Item);
                    bool can = have >= w.Lot && _stall.Purse >= price;
                    string about = have < w.Lot ? $"Tu en as {have}, il en faut {w.Lot}" : _stall.Purse < price ? "Le marchand n'a plus assez d'or" : old is { Wear: > 0 } ? $"Tu en as {have}, l'usure en baisse le prix" : $"Tu en as {have}";
                    Control buttons = UiKit.Row(6).With(Deal("Vendre", can, () => _stall.Sell(_player.Bag, w)), Deal("Tout", can && have >= w.Lot * 2, () => SellAll(w)));
                    _list.AddChild(Row(w.Item, w.Lot, about, Price(price, true), buttons));
                }
                if (mine.Count == 0) _list.AddChild(Note("Rien dans ton sac ne l'intéresse."));
                _list.AddChild(Note(_stall.Kind switch
                {
                    Merchant.Smith => "Le forgeron achète le minerai, les outils, les armes et les armures, et les paie mieux que les autres.",
                    Merchant.Herbalist => "L'herboriste achète la nourriture, les remèdes et tout ce qui touche à l'éther, et les paie mieux que les autres.",
                    _ => "Le marchand prend presque tout. Le forgeron et l'herboriste paient mieux ce qu'ils connaissent.",
                }));
                break;
            case Tab.Mend:
                List<ItemStack> damaged = _player.Damaged;
                int all = damaged.Sum(Stall.Fee);
                if (damaged.Count > 1) _list.AddChild(UiKit.Row(12).With(Fill(UiKit.Label("Tout remettre à neuf", 18, null, false, true)), Price(all, gold >= all), Deal("Tout réparer", gold >= all, () => MendAll(damaged)), new Control { CustomMinimumSize = new Vector2(6, 0) }));
                foreach (ItemStack s in damaged)
                {
                    int fee = Stall.Fee(s);
                    _list.AddChild(Row(s.Id, 1, WearBar.State(s), Price(fee, gold >= fee), Deal("Réparer", gold >= fee, () => MendAll([s]))));
                }
                _list.AddChild(Note(damaged.Count == 0 ? "Tout ton équipement est en parfait état." : "Le prix dépend de l'usure. Avec les bons matériaux, tu peux aussi réparer toi-même depuis ton sac."));
                break;
            default:
                foreach ((Barter b, bool left) in _stall.Swaps)
                    _list.AddChild(Row(b.Result, b.Count, left ? "" : "Déjà conclu, reviens demain", Cost(b),
                        Deal("Troquer", left && b.Cost.All(c => _player.Bag.CountOf(c.Item) >= c.Count), () => _stall.Swap(_player.Bag, b), () => _events.OnItemGained(b.Result, b.Count))));
                _list.AddChild(Note("Sans argent, sans marchander : chaque troc se fait une fois par jour."));
                break;
        }
    }

    private Deal MendAll(List<ItemStack> pieces)
    {
        foreach (ItemStack s in pieces)
            if (_stall!.Repair(_player.Bag, s) is var deal && deal != Villages.Deal.Done) return deal;
        _player.Worn.Touch();
        Sfx.Play("enclume", 0.7f);
        return Villages.Deal.Done;
    }

    private static Label Fill(Label l) { l.SizeFlagsHorizontal = SizeFlags.ExpandFill; l.SizeFlagsVertical = SizeFlags.ShrinkCenter; return l; }

    private Deal SellAll(Ware w)
    {
        Deal first = _stall!.Sell(_player.Bag, w), next = first;
        while (next == Villages.Deal.Done) next = _stall.Sell(_player.Bag, w);
        return first;
    }

    private Button Deal(string text, bool can, Func<Deal> act, Action? done = null, string? wanted = null)
    {
        var b = new Button { Text = text, Disabled = !can, CustomMinimumSize = new Vector2(text == "Tout" ? 62 : 104, 42), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        b.Pressed += () =>
        {
            Deal result = act();
            if (result == Villages.Deal.Done) { Sfx.Play("pieces", 0.7f); done?.Invoke(); _events.OnFeat("commerce"); }
            Refresh(result switch { Villages.Deal.NoRoom => wanted == null ? "Ton sac est plein." : _player.Bag.Refusal(wanted), Villages.Deal.NoCoin => "Il te manque des pièces.", Villages.Deal.NoPurse => "Le marchand n'a plus assez d'or.", _ => " " });
        };
        return b;
    }

    private static Control Row(string item, int lot, string about, Control price, Control act)
    {
        ItemDef def = Catalog.Items[item];
        string stats = def.Stats is { Length: > 0 } s ? s : def.Info;
        var text = UiKit.Column(1);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        text.MouseFilter = MouseFilterEnum.Pass;
        text.TooltipText = $"{def.Name}\n{def.Info}\n{def.Stats}".TrimEnd();
        Label info = UiKit.Label(stats, 14, UiKit.Muted);
        info.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        text.With(UiKit.Label(lot > 1 ? $"{def.Name} ×{lot}" : def.Name, 18, null, false, true), info);
        if (about != "") text.AddChild(UiKit.Label(about, 14, UiKit.Amber.Lightened(0.2f)));
        price.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return UiKit.Row(12).With(Icon(item, 48), text, price, act, new Control { CustomMinimumSize = new Vector2(6, 0) });
    }

    private static Control Price(int price, bool enough) => UiKit.Row(4).With(UiKit.Label(price.ToString(), 20, enough ? UiKit.Gold : UiKit.Red.Lightened(0.15f), false, true), CoinIcon(22));

    private Control Cost(Barter b)
    {
        var cost = UiKit.Row(12);
        foreach ((string item, int count) in b.Cost)
        {
            int have = _player.Bag.CountOf(item);
            var pair = UiKit.Row(3);
            pair.TooltipText = Catalog.Items[item].Name;
            cost.AddChild(pair.With(Icon(item, 28), UiKit.Label($"{Math.Min(have, count)}/{count}", 17, have >= count ? UiKit.Green : UiKit.Muted)));
        }
        return cost;
    }

    private static Label Note(string text)
    {
        Label l = UiKit.Label(text, 15, UiKit.Muted);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(620, 0);
        return l;
    }

    private static TextureRect Icon(string item, int size) => new() { Texture = UiKit.Icon(item), CustomMinimumSize = new Vector2(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
    private static TextureRect CoinIcon(int size) => Icon(Market.Coin, size);
}
