// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Sillet.App.Services;
using Sillet.Net;

namespace Sillet.App.ViewModels
{
    public interface IAddonPage
    {
        void Opened();
    }

    public abstract class PluginBlock
    {
    }

    public sealed class PluginHeading : PluginBlock
    {
        public PluginHeading(string text)
        {
            Text = text;
        }

        public string Text { get; }
    }

    public sealed class PluginText : PluginBlock
    {
        public PluginText(string text, bool muted)
        {
            Text = text;
            Muted = muted;
        }

        public string Text { get; }
        public bool Muted { get; }
    }

    public sealed class PluginStat
    {
        public PluginStat(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
    }

    public sealed class PluginStats : PluginBlock
    {
        public PluginStats(IList<PluginStat> items)
        {
            Items = items;
            ColumnCount = Math.Max(1, Math.Min(6, items.Count));
        }

        public IList<PluginStat> Items { get; }
        public int ColumnCount { get; }
    }

    public sealed class PluginBar
    {
        public PluginBar(string label, string detail, string value, double width)
        {
            Label = label;
            Detail = detail;
            Value = value;
            Width = width;
        }

        public string Label { get; }
        public string Detail { get; }
        public string Value { get; }
        public double Width { get; }
        public bool HasDetail => !string.IsNullOrEmpty(Detail);
    }

    public sealed class PluginBars : PluginBlock
    {
        public PluginBars(string title, IList<PluginBar> items)
        {
            Title = title;
            Items = items;
        }

        public string Title { get; }
        public bool HasTitle => !string.IsNullOrEmpty(Title);
        public IList<PluginBar> Items { get; }
    }

    public sealed class PluginRow
    {
        public PluginRow(IList<string> cells, int columnCount)
        {
            Cells = cells;
            ColumnCount = columnCount;
        }

        public IList<string> Cells { get; }
        public int ColumnCount { get; }
    }

    public sealed class PluginTable : PluginBlock
    {
        public PluginTable(PluginRow header, IList<PluginRow> rows)
        {
            Header = header;
            Rows = rows;
        }

        public PluginRow Header { get; }
        public IList<PluginRow> Rows { get; }
    }

    public sealed class PluginButton
    {
        public PluginButton(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }
        public string Label { get; }
    }

    public sealed class PluginButtons : PluginBlock
    {
        public PluginButtons(IList<PluginButton> items)
        {
            Items = items;
        }

        public IList<PluginButton> Items { get; }
    }

    public sealed class PluginDivider : PluginBlock
    {
    }

    public static class PluginBlocks
    {
        private const int MaxBlocks = 200;
        private const int MaxItems = 100;
        private const int MaxRows = 500;
        private const int MaxColumns = 8;
        private const double MaxBar = 320;

        public static List<PluginBlock> Parse(JsonValue array)
        {
            var result = new List<PluginBlock>();
            if (array == null || !array.IsArray) return result;
            foreach (var item in array.Items.Take(MaxBlocks))
            {
                if (!item.IsObject) continue;
                var block = ParseBlock(item);
                if (block != null) result.Add(block);
            }
            return result;
        }

        private static PluginBlock ParseBlock(JsonValue item)
        {
            var type = JsonFileStore.Text(item, "type");
            switch (type)
            {
                case "heading":
                    return new PluginHeading(Clip(JsonFileStore.Text(item, "text"), 200));
                case "text":
                    return new PluginText(Clip(JsonFileStore.Text(item, "text"), 4000), IsTrue(item, "muted"));
                case "divider":
                    return new PluginDivider();
                case "stats":
                    var stats = new List<PluginStat>();
                    foreach (var entry in Items(item, "items"))
                        if (entry.IsObject) stats.Add(new PluginStat(Clip(JsonFileStore.Text(entry, "label"), 60), Clip(Value(entry, "value"), 60)));
                    return stats.Count == 0 ? null : new PluginStats(stats);
                case "bars":
                    var raw = new List<KeyValuePair<PluginBar, decimal>>();
                    foreach (var entry in Items(item, "items"))
                    {
                        if (!entry.IsObject) continue;
                        var amount = JsonFileStore.Number(entry, "value") ?? 0;
                        var bar = new PluginBar(Clip(JsonFileStore.Text(entry, "label"), 60), Clip(JsonFileStore.Text(entry, "detail"), 200), Clip(JsonFileStore.Text(entry, "text") ?? amount.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), 40), 0);
                        raw.Add(new KeyValuePair<PluginBar, decimal>(bar, Math.Max(0, amount)));
                    }
                    if (raw.Count == 0) return null;
                    var top = raw.Max(pair => pair.Value);
                    var bars = raw.Select(pair => new PluginBar(pair.Key.Label, pair.Key.Detail, pair.Key.Value, top <= 0 ? 6 : Math.Max(6, MaxBar * (double)(pair.Value / top)))).ToList();
                    return new PluginBars(Clip(JsonFileStore.Text(item, "title"), 80), bars);
                case "table":
                    var columns = Items(item, "columns").Where(c => c.IsString).Select(c => Clip(c.AsString(), 60)).Take(MaxColumns).ToList();
                    if (columns.Count == 0) return null;
                    var rows = new List<PluginRow>();
                    foreach (var row in Items(item, "rows", MaxRows))
                    {
                        if (!row.IsArray) continue;
                        var cells = row.Items.Take(columns.Count).Select(c => Clip(c.IsString ? c.AsString() : c.ToJson(), 120)).ToList();
                        while (cells.Count < columns.Count) cells.Add("");
                        rows.Add(new PluginRow(cells, columns.Count));
                    }
                    return new PluginTable(new PluginRow(columns, columns.Count), rows);
                case "buttons":
                    var buttons = new List<PluginButton>();
                    foreach (var entry in Items(item, "items", 12))
                    {
                        if (!entry.IsObject) continue;
                        var id = JsonFileStore.Text(entry, "id");
                        var label = Clip(JsonFileStore.Text(entry, "label"), 40);
                        if (!string.IsNullOrEmpty(id) && id.Length <= 60 && label.Length > 0) buttons.Add(new PluginButton(id, label));
                    }
                    return buttons.Count == 0 ? null : new PluginButtons(buttons);
                default:
                    return null;
            }
        }

        private static IEnumerable<JsonValue> Items(JsonValue item, string name, int limit = MaxItems)
        {
            JsonValue list;
            return item.TryGet(name, out list) && list.IsArray ? list.Items.Take(limit) : Enumerable.Empty<JsonValue>();
        }

        private static string Value(JsonValue item, string name)
        {
            JsonValue value;
            if (!item.TryGet(name, out value)) return "";
            return value.IsString ? value.AsString() : value.IsNull ? "" : value.ToJson();
        }

        private static bool IsTrue(JsonValue item, string name)
        {
            JsonValue value;
            return item.TryGet(name, out value) && value.Kind == JsonKind.Bool && value.IsTrue;
        }

        private static string Clip(string text, int length)
        {
            text = text ?? "";
            return text.Length <= length ? text : text.Substring(0, length);
        }
    }

    public sealed class PluginPageViewModel : ObservableObject, IAddonPage
    {
        private readonly PluginRuntime runtime;
        private string status = "";

        public PluginPageViewModel(PluginRuntime runtime, AddonPage page)
        {
            this.runtime = runtime;
            Id = page.Id;
            Title = page.Title;
            Glyph = page.Glyph;
            Blocks = new ObservableCollection<PluginBlock>();
            ClickCommand = new RelayCommand(id =>
            {
                var text = id as string;
                if (!string.IsNullOrEmpty(text)) runtime.Click(Id, text);
            });
        }

        public string Id { get; }
        public string Title { get; }
        public string Glyph { get; }
        public ObservableCollection<PluginBlock> Blocks { get; }
        public RelayCommand ClickCommand { get; }
        public bool HasBlocks => Blocks.Count > 0;
        public bool HasStatus => !string.IsNullOrEmpty(status);

        public string Status
        {
            get { return status; }
            set
            {
                if (Set(ref status, value ?? "")) Raise(nameof(HasStatus));
            }
        }

        public void Apply(IList<PluginBlock> blocks)
        {
            Blocks.Clear();
            foreach (var block in blocks) Blocks.Add(block);
            Raise(nameof(HasBlocks));
        }

        public void Opened()
        {
            runtime.PageOpened(Id);
        }
    }

    public sealed class PluginRuntime
    {
        private readonly MainViewModel main;
        private readonly SynchronizationContext context;
        private readonly Dictionary<string, PluginPageViewModel> pages = new Dictionary<string, PluginPageViewModel>();
        private PluginProcess process;
        private int windowCount;
        private DateTime windowStart = DateTime.UtcNow;

        public PluginRuntime(MainViewModel main, AddonManifest manifest)
        {
            this.main = main;
            Manifest = manifest;
            context = SynchronizationContext.Current;
        }

        public AddonManifest Manifest { get; }
        public bool IsRunning => process != null && process.IsRunning;

        public PluginPageViewModel PageFor(AddonPage page)
        {
            PluginPageViewModel result;
            if (!pages.TryGetValue(page.Id, out result)) pages[page.Id] = result = new PluginPageViewModel(this, page);
            return result;
        }

        public void Start()
        {
            if (IsRunning) return;
            foreach (var page in pages.Values) page.Status = Loc.T("Starting");
            var started = new PluginProcess(Manifest);
            started.Received += message => Post(() => Handle(started, message));
            started.Stopped += reason => Post(() => Ended(started, reason));
            var error = started.Start();
            if (error != null)
            {
                foreach (var page in pages.Values) page.Status = Loc.F("The plugin could not start: {0}", error);
                return;
            }
            process = started;
            started.Send(new { type = "start", api = 1, version = AppInfo.CurrentVersion, permissions = Manifest.Permissions });
        }

        public void Stop()
        {
            var current = process;
            process = null;
            if (current != null) current.Stop();
            foreach (var page in pages.Values)
            {
                page.Blocks.Clear();
                page.Status = Loc.T("The plugin is off");
            }
        }

        public void PageOpened(string pageId)
        {
            if (process != null) process.Send(new { type = "open", page = pageId });
        }

        public void Click(string pageId, string buttonId)
        {
            if (process != null) process.Send(new { type = "click", page = pageId, id = buttonId });
        }

        private void Post(Action action)
        {
            if (context == null) action();
            else context.Post(state => action(), null);
        }

        private void Ended(PluginProcess ended, string reason)
        {
            if (!ReferenceEquals(process, ended)) return;
            process = null;
            var text = string.IsNullOrEmpty(reason) ? Loc.T("The plugin stopped") : Loc.F("The plugin stopped: {0}", reason);
            foreach (var page in pages.Values) page.Status = text;
        }

        private bool Allowed(string permission)
        {
            return Manifest.Permissions.Contains(permission);
        }

        private bool TooBusy()
        {
            var now = DateTime.UtcNow;
            if ((now - windowStart).TotalSeconds >= 1)
            {
                windowStart = now;
                windowCount = 0;
            }
            return ++windowCount > 60;
        }

        private void Handle(PluginProcess from, JsonValue message)
        {
            if (!ReferenceEquals(process, from) || TooBusy()) return;
            switch (JsonFileStore.Text(message, "type"))
            {
                case "render":
                    var pageId = JsonFileStore.Text(message, "page") ?? "main";
                    PluginPageViewModel page;
                    JsonValue blocks;
                    if (pages.TryGetValue(pageId, out page) && message.TryGet("blocks", out blocks))
                    {
                        page.Status = "";
                        page.Apply(PluginBlocks.Parse(blocks));
                    }
                    break;
                case "toast":
                    var text = JsonFileStore.Text(message, "text");
                    if (Allowed("notify") && !string.IsNullOrWhiteSpace(text)) main.ShowToast(text.Length > 160 ? text.Substring(0, 160) : text);
                    break;
                case "request":
                    Respond(from, message);
                    break;
            }
        }

        private void Respond(PluginProcess from, JsonValue message)
        {
            JsonValue idValue;
            if (!message.TryGet("id", out idValue)) return;
            var id = idValue.IsNumber ? (object)idValue.AsInt() : idValue.IsString ? idValue.AsString() : null;
            if (id == null) return;
            var method = JsonFileStore.Text(message, "method") ?? "";
            JsonValue parameters;
            if (!message.TryGet("params", out parameters)) parameters = JsonValue.Null;
            try
            {
                var result = Answer(method, parameters);
                from.Send(new { type = "response", id = id, result = result });
            }
            catch (InvalidOperationException ex)
            {
                from.Send(new { type = "response", id = id, error = ex.Message });
            }
        }

        private object Answer(string method, JsonValue parameters)
        {
            switch (method)
            {
                case "wallet.info":
                    return new Dictionary<string, object>
                    {
                        { "api", 1 },
                        { "version", AppInfo.CurrentVersion },
                        { "currency", main.Currency },
                        { "hideBalances", main.HideBalances },
                        { "unlocked", main.IsUnlocked },
                    };
                case "activity.list":
                    Require("activity");
                    return ActivityList(parameters);
                case "balances.list":
                    Require("balances");
                    return main.AllAssets.Select(asset => (object)new Dictionary<string, object>
                    {
                        { "symbol", asset.Symbol },
                        { "network", asset.Network },
                        { "networkId", asset.Chain.Id },
                        { "amount", asset.Balance },
                        { "fiat", asset.FiatValue },
                        { "loaded", asset.BalanceLoaded },
                    }).ToList();
                case "open.url":
                    Require("links");
                    var url = parameters.IsObject ? JsonFileStore.Text(parameters, "url") : null;
                    if (!AddonStore.IsSafeUrl(url)) throw new InvalidOperationException("Only https links are allowed");
                    main.Ui.OpenUrl(url);
                    return true;
                default:
                    throw new InvalidOperationException("Unknown method " + method);
            }
        }

        private void Require(string permission)
        {
            if (!Allowed(permission)) throw new InvalidOperationException("The plugin did not ask for the " + permission + " permission");
            if (!main.IsUnlocked || main.Wallet == null) throw new InvalidOperationException("The wallet is locked");
        }

        private object ActivityList(JsonValue parameters)
        {
            var limit = 500;
            if (parameters.IsObject)
            {
                var asked = JsonFileStore.Number(parameters, "limit");
                if (asked.HasValue) limit = (int)Math.Max(1, Math.Min(500, asked.Value));
            }
            var mine = new HashSet<string>(main.Wallet.Chains.Select(chain => chain.Address).Where(address => address != null));
            return main.History.Entries
                .Where(entry => mine.Contains(entry.OwnAddress))
                .OrderByDescending(entry => entry.TimeUtc)
                .Take(limit)
                .Select(entry => (object)new Dictionary<string, object>
                {
                    { "time", entry.TimeUtc.ToString("o", System.Globalization.CultureInfo.InvariantCulture) },
                    { "networkId", entry.ChainId },
                    { "network", entry.Network },
                    { "symbol", entry.Symbol },
                    { "amount", entry.Amount },
                    { "fee", entry.Fee },
                    { "feeSymbol", entry.FeeSymbol },
                    { "incoming", entry.Incoming },
                    { "swap", !entry.Incoming && main.Swaps.ByDeposit(entry.To) != null },
                })
                .ToList();
        }
    }
}
