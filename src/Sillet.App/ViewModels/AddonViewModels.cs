// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sillet.App.Services;

namespace Sillet.App.ViewModels
{
    public sealed class AddonRow : ObservableObject
    {
        private readonly MainViewModel main;
        private readonly AddonsViewModel owner;

        public AddonRow(MainViewModel main, AddonsViewModel owner, AddonManifest manifest)
        {
            this.main = main;
            this.owner = owner;
            Manifest = manifest;
            OpenLinkCommand = new RelayCommand(url =>
            {
                var text = url as string;
                if (AddonStore.IsSafeUrl(text)) main.Ui.OpenUrl(text);
            });
            RemoveCommand = new AsyncCommand(() => owner.RemoveAsync(this));
        }

        public AddonManifest Manifest { get; }
        public RelayCommand OpenLinkCommand { get; }
        public AsyncCommand RemoveCommand { get; }
        public string Name => Manifest.Name;
        public string Description => Manifest.Description;
        public string Initial => Manifest.Name.Substring(0, 1).ToUpperInvariant();
        public string Version => string.IsNullOrEmpty(Manifest.Version) ? "" : "v" + Manifest.Version;
        public bool HasVersion => !string.IsNullOrEmpty(Manifest.Version);
        public string Author => string.IsNullOrEmpty(Manifest.Author) ? "" : Loc.F("by {0}", Manifest.Author);
        public bool HasAuthor => !string.IsNullOrEmpty(Manifest.Author);
        public bool HasShortcut => Manifest.HasShortcut;
        public bool HasLinks => Manifest.Links.Count > 0;
        public System.Collections.Generic.IList<AddonLink> Links => Manifest.Links;

        public IList<string> Abilities
        {
            get
            {
                var items = new List<string>();
                if (Manifest.HasShortcut) items.Add(Loc.F("Sidebar shortcut: {0}", Manifest.ShortcutTitle));
                if (Manifest.IsProgram) items.Add(Loc.T("Runs a program"));
                foreach (var page in Manifest.Pages) items.Add(Loc.F("Sidebar page: {0}", page.Title));
                foreach (var permission in Manifest.Permissions) items.Add(PermissionText(permission));
                if (Manifest.Links.Count > 0) items.Add(Manifest.Links.Count == 1 ? Loc.T("1 link") : Loc.F("{0} links", Manifest.Links.Count));
                return items;
            }
        }

        public static string PermissionText(string permission)
        {
            switch (permission)
            {
                case "activity": return Loc.T("Can read your activity");
                case "balances": return Loc.T("Can read your balances");
                case "notify": return Loc.T("Can show messages");
                case "links": return Loc.T("Can open web links");
                default: return permission;
            }
        }

        public bool IsProgram => Manifest.IsProgram;
        public bool ProgramBlocked => Manifest.IsProgram && !AddonsViewModel.ProgramsSupported;
        public bool NeedsApproval => Manifest.IsProgram && owner.IsEnabled(Manifest.Id) && !owner.IsApproved(Manifest);
        public string StatusText => NeedsApproval ? Loc.T("Needs your approval") : IsEnabled ? Loc.T("On") : Loc.T("Off");

        public void Refresh()
        {
            Raise(nameof(IsEnabled), nameof(StatusText), nameof(NeedsApproval));
        }

        public bool IsEnabled
        {
            get { return owner.IsEnabled(Manifest.Id); }
            set
            {
                if (value && ProgramBlocked)
                {
                    main.ShowToast(Loc.T("Program plugins only run on computers"), true);
                    Refresh();
                    return;
                }
                if (value && Manifest.IsProgram && !owner.IsApproved(Manifest))
                {
                    var ignored = owner.ApproveAsync(this);
                    Refresh();
                    return;
                }
                owner.SetEnabled(Manifest.Id, value);
                Refresh();
            }
        }
    }

    public sealed class AddonNavItem : ObservableObject
    {
        private readonly MainViewModel main;
        private readonly IAddonPage page;

        public AddonNavItem(MainViewModel main, string title, string glyph, string url, IAddonPage page)
        {
            this.main = main;
            this.page = page;
            Title = title;
            Glyph = glyph;
            Command = new RelayCommand(() =>
            {
                if (page != null) main.ShowAddonPage(page);
                else if (AddonStore.IsSafeUrl(url)) main.Ui.OpenUrl(url);
            });
        }

        public string Title { get; }
        public string Glyph { get; }
        public RelayCommand Command { get; }
        public bool IsCurrent => page != null && ReferenceEquals(main.CurrentPage, page);

        public void RefreshCurrent()
        {
            Raise(nameof(IsCurrent));
        }
    }

    public sealed class RecapPeriod : ObservableObject
    {
        private bool selected;

        public RecapPeriod(string key, string title)
        {
            Key = key;
            Title = title;
        }

        public string Key { get; }
        public string Title { get; }

        public bool IsSelected
        {
            get { return selected; }
            set { Set(ref selected, value); }
        }
    }

    public sealed class RecapTile
    {
        public RecapTile(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
    }

    public sealed class RecapBar
    {
        public RecapBar(string title, string detail, string count, double width)
        {
            Title = title;
            Detail = detail;
            Count = count;
            Width = width;
        }

        public string Title { get; }
        public string Detail { get; }
        public string Count { get; }
        public double Width { get; }
        public bool HasDetail => !string.IsNullOrEmpty(Detail);
    }

    public sealed class RecapFact
    {
        public RecapFact(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
    }

    public sealed class AddonPageViewModel : ObservableObject, IAddonPage
    {
        private const double MaxBar = 260;
        private readonly MainViewModel main;
        private string periodKey = "all";

        public AddonPageViewModel(MainViewModel main, AddonPage page)
        {
            this.main = main;
            Title = page.Title;
            Glyph = page.Glyph;
            Widget = page.Widget;
            Periods = new List<RecapPeriod>
            {
                new RecapPeriod("all", Loc.T("All time")) { IsSelected = true },
                new RecapPeriod("year", Loc.T("This year")),
                new RecapPeriod("month", Loc.T("Last 30 days")),
            };
            SetPeriodCommand = new RelayCommand(key =>
            {
                var chosen = key as string;
                if (chosen == null) return;
                periodKey = chosen;
                foreach (var option in Periods) option.IsSelected = option.Key == chosen;
                Refresh();
            });
            Tiles = new ObservableCollection<RecapTile>();
            Facts = new ObservableCollection<RecapFact>();
            Coins = new ObservableCollection<RecapBar>();
            Networks = new ObservableCollection<RecapBar>();
            Fees = new ObservableCollection<RecapFact>();
        }

        public string Title { get; }
        public string Glyph { get; }
        public string Widget { get; }

        public void Opened()
        {
            Refresh();
        }

        public IList<RecapPeriod> Periods { get; }
        public RelayCommand SetPeriodCommand { get; }
        public ObservableCollection<RecapTile> Tiles { get; }
        public ObservableCollection<RecapFact> Facts { get; }
        public ObservableCollection<RecapBar> Coins { get; }
        public ObservableCollection<RecapBar> Networks { get; }
        public ObservableCollection<RecapFact> Fees { get; }

        private bool hasData;
        public bool HasData
        {
            get { return hasData; }
            private set { if (Set(ref hasData, value)) Raise(nameof(IsEmpty)); }
        }

        public bool IsEmpty => !hasData;
        public bool HasFees => Fees.Count > 0;

        private string Amount(decimal value, string symbol)
        {
            return main.HideBalances ? Formatters.Hidden : Formatters.Crypto(value) + " " + symbol;
        }

        private static string Times(int count)
        {
            return count == 1 ? Loc.T("1 transfer") : Loc.F("{0} transfers", count);
        }

        public void Refresh()
        {
            var culture = Loc.Instance.Culture;
            var mine = new HashSet<string>(main.Wallet.Chains.Select(c => c.Address).Where(a => a != null));
            var now = DateTime.UtcNow;
            var from = periodKey == "month" ? now.AddDays(-30) : periodKey == "year" ? new DateTime(DateTime.Now.Year, 1, 1).ToUniversalTime() : DateTime.MinValue;
            var list = main.History.Entries.Where(e => mine.Contains(e.OwnAddress) && e.TimeUtc >= from).OrderBy(e => e.TimeUtc).ToList();
            Tiles.Clear();
            Facts.Clear();
            Coins.Clear();
            Networks.Clear();
            Fees.Clear();
            HasData = list.Count > 0;
            Raise(nameof(HasFees));
            if (list.Count == 0) return;

            var sent = list.Where(e => !e.Incoming).ToList();
            var received = list.Where(e => e.Incoming).ToList();
            var swaps = sent.Count(e => main.Swaps.ByDeposit(e.To) != null);
            var days = list.GroupBy(e => e.TimeUtc.ToLocalTime().Date).ToList();
            Tiles.Add(new RecapTile(Loc.T("Transfers"), list.Count.ToString(culture)));
            Tiles.Add(new RecapTile(Loc.T("Sent"), sent.Count.ToString(culture)));
            Tiles.Add(new RecapTile(Loc.T("Received"), received.Count.ToString(culture)));
            Tiles.Add(new RecapTile(Loc.T("Swaps"), swaps.ToString(culture)));
            Tiles.Add(new RecapTile(Loc.T("Active days"), days.Count.ToString(culture)));
            Tiles.Add(new RecapTile(Loc.T("Networks"), list.Select(e => e.ChainId).Distinct().Count().ToString(culture)));

            var busiestDay = days.OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First();
            var months = list.GroupBy(e => new DateTime(e.TimeUtc.ToLocalTime().Year, e.TimeUtc.ToLocalTime().Month, 1)).ToList();
            var busiestMonth = months.OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First();
            var last = list[list.Count - 1];
            Facts.Add(new RecapFact(Loc.T("First activity"), list[0].TimeUtc.ToLocalTime().ToString("MMM d, yyyy", culture)));
            Facts.Add(new RecapFact(Loc.T("Last transfer"), last.TimeUtc.ToLocalTime().ToString("MMM d, yyyy", culture) + "  ·  " + (last.Incoming ? Loc.T("Received") : Loc.T("Sent")) + " " + last.Symbol));
            Facts.Add(new RecapFact(Loc.T("Busiest day"), busiestDay.Key.ToString("MMM d, yyyy", culture) + "  ·  " + Times(busiestDay.Count())));
            Facts.Add(new RecapFact(Loc.T("Busiest month"), busiestMonth.Key.ToString("MMMM yyyy", culture) + "  ·  " + Times(busiestMonth.Count())));

            var byCoin = list.GroupBy(e => e.Symbol).OrderByDescending(g => g.Count()).Take(6).ToList();
            var topCoin = byCoin.Count == 0 ? 1 : byCoin[0].Count();
            foreach (var group in byCoin)
            {
                var inTotal = group.Where(e => e.Incoming).Sum(e => e.Amount);
                var outTotal = group.Where(e => !e.Incoming).Sum(e => e.Amount);
                var parts = new List<string>();
                if (inTotal > 0) parts.Add(Loc.F("Received {0}", Amount(inTotal, group.Key)));
                if (outTotal > 0) parts.Add(Loc.F("Sent {0}", Amount(outTotal, group.Key)));
                Coins.Add(new RecapBar(group.Key, string.Join("  ·  ", parts), group.Count().ToString(culture), Math.Max(6, MaxBar * group.Count() / topCoin)));
            }

            var byNetwork = list.GroupBy(e => e.Network ?? e.ChainId).OrderByDescending(g => g.Count()).Take(6).ToList();
            var topNetwork = byNetwork.Count == 0 ? 1 : byNetwork[0].Count();
            foreach (var group in byNetwork)
                Networks.Add(new RecapBar(group.Key, "", group.Count().ToString(culture), Math.Max(6, MaxBar * group.Count() / topNetwork)));

            foreach (var group in sent.Where(e => !string.IsNullOrEmpty(e.FeeSymbol) && e.Fee > 0).GroupBy(e => e.FeeSymbol).OrderByDescending(g => g.Count()))
                Fees.Add(new RecapFact(group.Key, Amount(group.Sum(e => e.Fee), group.Key)));
            Raise(nameof(HasFees));
        }
    }

    public sealed class AddonsViewModel : ObservableObject
    {
        private readonly MainViewModel main;
        private readonly Dictionary<string, AddonPageViewModel> pages = new Dictionary<string, AddonPageViewModel>();
        private readonly Dictionary<string, PluginRuntime> runtimes = new Dictionary<string, PluginRuntime>();

        public static bool ProgramsSupported { get; set; } = true;

        public AddonsViewModel(MainViewModel main)
        {
            this.main = main;
            Rows = new ObservableCollection<AddonRow>();
            NavItems = new ObservableCollection<AddonNavItem>();
            OpenFolderCommand = new RelayCommand(() =>
            {
                Directory.CreateDirectory(AddonStore.Folder);
                main.Ui.OpenFolder(AddonStore.Folder);
            });
            ReloadCommand = new RelayCommand(() => Reload());
            CopyExampleCommand = new RelayCommand(() =>
            {
                main.Ui.CopyToClipboard(AddonStore.Example());
                main.ShowToast(Loc.T("Example copied. Save it as hello.sillet in the plugins folder"));
            });
            ImportCommand = new AsyncCommand(async () =>
            {
                var path = main.Ui.PickOpenPath("Sillet plugin|*.sillet;*.zip|All files|*.*");
                if (path == null && main.Ui.SharesFiles) path = await main.Ui.PickBackupFileAsync();
                if (path == null) return;
                var manifest = AddonStore.Import(path);
                if (manifest == null)
                {
                    main.ShowToast(Loc.T("That file is not a valid plugin"), true);
                    return;
                }
                Reload();
                main.ShowToast(Loc.F("{0} added. Switch it on to use it", manifest.Name));
            });
            InstallRecapCommand = new RelayCommand(() =>
            {
                if (!AddonStore.InstallRecap())
                {
                    main.ShowToast(Loc.T("Could not save the plugin"), true);
                    return;
                }
                SetEnabled(AddonStore.RecapId, true);
                Reload();
                main.ShowToast(Loc.T("Activity recap added. Find it in the sidebar"));
            });
            Reload();
        }

        public ObservableCollection<AddonRow> Rows { get; }
        public ObservableCollection<AddonNavItem> NavItems { get; }
        public RelayCommand OpenFolderCommand { get; }
        public RelayCommand ReloadCommand { get; }
        public RelayCommand CopyExampleCommand { get; }
        public AsyncCommand ImportCommand { get; }
        public RelayCommand InstallRecapCommand { get; }
        public bool HasRows => Rows.Count > 0;
        public bool HasPages => NavItems.Count > 0;
        public bool IsEmpty => Rows.Count == 0;
        public bool CanInstallRecap => Rows.All(r => r.Manifest.Id != AddonStore.RecapId);
        public string CountText => Rows.Count == 1 ? Loc.T("1 plugin") : Loc.F("{0} plugins", Rows.Count);

        public bool IsEnabled(string id)
        {
            return (main.Settings.EnabledAddons ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Contains(id);
        }

        private bool IsOnProgramList(string list, string entry)
        {
            return (list ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Contains(entry);
        }

        public bool IsApproved(AddonManifest manifest)
        {
            return IsOnProgramList(main.Settings.ApprovedPlugins, manifest.Id + "=" + AddonStore.Fingerprint(manifest));
        }

        public async System.Threading.Tasks.Task ApproveAsync(AddonRow row)
        {
            var manifest = row.Manifest;
            var allowed = manifest.Permissions.Count == 0 ? Loc.T("It asked for no access to your data") : string.Join(", ", manifest.Permissions.Select(AddonRow.PermissionText));
            var body = Loc.F("This plugin runs a program on your computer: {0}", manifest.CommandLine) + "\n\n" +
                       Loc.F("Access it asked for: {0}", allowed) + "\n\n" +
                       Loc.T("Sillet never gives it your keys or recovery phrase and offers it no way to sign or send. But a program runs with your Windows user rights, so only continue if you trust who made it. It stops when you lock Sillet, and Sillet asks again if its files change");
            if (!await main.ConfirmAsync(Loc.F("Run {0}?", manifest.Name), body, Loc.T("Run plugin"), true))
            {
                row.Refresh();
                return;
            }
            var kept = (main.Settings.ApprovedPlugins ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(entry => !entry.StartsWith(manifest.Id + "=")).ToList();
            kept.Add(manifest.Id + "=" + AddonStore.Fingerprint(manifest));
            main.Settings.ApprovedPlugins = string.Join(";", kept);
            main.Settings.Save();
            SetEnabled(manifest.Id, true);
            row.Refresh();
        }

        public void StartPrograms()
        {
            if (!ProgramsSupported) return;
            foreach (var row in Rows)
            {
                var manifest = row.Manifest;
                if (!manifest.IsProgram) continue;
                PluginRuntime runtime;
                if (!runtimes.TryGetValue(manifest.Id, out runtime)) continue;
                if (IsEnabled(manifest.Id) && IsApproved(manifest)) runtime.Start();
                else runtime.Stop();
            }
        }

        public void StopPrograms()
        {
            foreach (var runtime in runtimes.Values) runtime.Stop();
        }

        public void SetEnabled(string id, bool on)
        {
            var ids = (main.Settings.EnabledAddons ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            ids.Remove(id);
            if (on) ids.Add(id);
            main.Settings.EnabledAddons = string.Join(",", ids);
            main.Settings.Save();
            RefreshNav();
            if (main.IsUnlocked) StartPrograms();
        }

        public async Task RemoveAsync(AddonRow row)
        {
            if (!await main.ConfirmAsync(Loc.F("Remove {0}", row.Name), Loc.T("The plugin file is deleted from the plugins folder. You can add it again any time"), Loc.T("Remove"), true)) return;
            SetEnabled(row.Manifest.Id, false);
            if (!AddonStore.Remove(row.Manifest))
            {
                main.ShowToast(Loc.T("Could not remove the plugin file"), true);
                return;
            }
            if (main.CurrentPage is IAddonPage) main.Navigate("home");
            PluginRuntime removed;
            if (runtimes.TryGetValue(row.Manifest.Id, out removed))
            {
                removed.Stop();
                runtimes.Remove(row.Manifest.Id);
            }
            Reload();
            main.ShowToast(Loc.F("{0} removed", row.Name));
        }

        public void Reload()
        {
            StopPrograms();
            Rows.Clear();
            foreach (var manifest in AddonStore.Load()) Rows.Add(new AddonRow(main, this, manifest));
            runtimes.Clear();
            RefreshNav();
            if (main.IsUnlocked) StartPrograms();
            Raise(nameof(HasRows), nameof(IsEmpty), nameof(CanInstallRecap), nameof(CountText));
        }

        public void RefreshCurrent()
        {
            foreach (var item in NavItems) item.RefreshCurrent();
        }

        private void RefreshNav()
        {
            NavItems.Clear();
            foreach (var row in Rows.Where(r => r.IsEnabled && (!r.Manifest.IsProgram || ProgramsSupported)))
            {
                if (row.Manifest.IsProgram && !runtimes.ContainsKey(row.Manifest.Id)) runtimes[row.Manifest.Id] = new PluginRuntime(main, row.Manifest);
                if (row.HasShortcut) NavItems.Add(new AddonNavItem(main, row.Manifest.ShortcutTitle, row.Manifest.ShortcutGlyph, row.Manifest.ShortcutUrl, null));
                for (int index = 0; index < row.Manifest.Pages.Count; index++)
                {
                    var spec = row.Manifest.Pages[index];
                    if (spec.Widget == AddonWidgets.Program)
                    {
                        var programPage = runtimes[row.Manifest.Id].PageFor(spec);
                        NavItems.Add(new AddonNavItem(main, programPage.Title, programPage.Glyph, null, programPage));
                        continue;
                    }
                    var key = row.Manifest.Id + "#" + index;
                    AddonPageViewModel page;
                    if (!pages.TryGetValue(key, out page)) pages[key] = page = new AddonPageViewModel(main, spec);
                    NavItems.Add(new AddonNavItem(main, page.Title, page.Glyph, null, page));
                }
            }
            Raise(nameof(HasPages));
        }
    }
}
