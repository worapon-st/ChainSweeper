using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChainSweep.Core.Content;
using ChainSweep.Core.Meta;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M7 Collection (GAMELOGIC §14): every item, consumable, event, boss and kit, with the ones not seen yet as "???".
/// Read-only view of the profile.
/// </summary>
public sealed partial class CollectionScreen : Control
{
    public event Action? BackPressed;

    private ContentDb _content = null!;
    private Label _body = null!;
    private Label _summary = null!;
    private Button _back = null!;

    /// <summary>The text shown (smoke test).</summary>
    public string BodyText => _body.Text;

    public void Bind(ContentDb content) => _content = content;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        AddChild(UiTheme.MakeDim(Palette.FeltDark));
        var box = UiTheme.MakeCentredPanel(this, 640);
        box.AddChild(new Label { Text = "COLLECTION", HorizontalAlignment = HorizontalAlignment.Center });
        _summary = new Label { ThemeTypeVariation = UiTheme.DimLabel, HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_summary);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(620, 380), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        box.AddChild(scroll);
        _body = new Label { Name = "CollectionBody", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(600, 0) };
        UiTheme.SetFontSize(_body, 12);
        scroll.AddChild(_body);
        _back = UiTheme.MakeButton("BACK");
        _back.Name = "CollectionBack";
        _back.Pressed += () => BackPressed?.Invoke();
        box.AddChild(_back);
    }

    public void Open(Profile p)
    {
        var c = p.Collection;
        var sb = new StringBuilder();
        int seen = 0, total = 0;
        Section(sb, "ITEMS", _content.ItemList, i => i.Id, i => i.Name, i => i.Text, c.Items, ref seen, ref total);
        Section(sb, "CONSUMABLES", _content.ConsumableList, i => i.Id, i => i.Name, i => i.Text, c.Consumables, ref seen, ref total);
        Section(sb, "EVENTS", _content.EventList, i => i.Id, i => i.Name, i => i.Text, c.Events, ref seen, ref total);
        Section(sb, "BOSSES", _content.BossList, i => i.Id, i => i.Name, i => i.Text, c.Bosses, ref seen, ref total);
        Section(sb, "KITS", _content.KitList, i => i.Id, i => i.Name, i => i.Text, c.Kits, ref seen, ref total);
        _body.Text = sb.ToString();
        _summary.Text = "Seen " + seen.ToString(CultureInfo.InvariantCulture) + " / " + total.ToString(CultureInfo.InvariantCulture);
        Show();
        _back.GrabFocus();
    }

    private static void Section<T>(StringBuilder sb, string title, IReadOnlyList<T> all, Func<T, string> id, Func<T, string> name,
        Func<T, string> text, List<string> seenIds, ref int seen, ref int total)
    {
        int here = 0;
        foreach (var x in all) if (seenIds.Contains(id(x))) here++;
        seen += here;
        total += all.Count;
        if (sb.Length > 0) sb.Append('\n');
        sb.Append(title).Append("  ").Append(here.ToString(CultureInfo.InvariantCulture)).Append('/')
          .Append(all.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var x in all)
        {
            if (seenIds.Contains(id(x))) sb.Append("  ").Append(name(x)).Append(" - ").Append(text(x)).Append('\n');
            else sb.Append("  ???\n");
        }
    }
}
