// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Sillet.Net;

namespace Sillet.App.Services
{
    public sealed class AddonLink
    {
        public AddonLink(string title, string url)
        {
            Title = title;
            Url = url;
        }

        public string Title { get; }
        public string Url { get; }
    }

    public sealed class AddonPage
    {
        public AddonPage(string id, string title, string glyph, string widget)
        {
            Id = id;
            Title = title;
            Glyph = glyph;
            Widget = widget;
        }

        public string Id { get; }
        public string Title { get; }
        public string Glyph { get; }
        public string Widget { get; }
    }

    public static class AddonWidgets
    {
        public const string ActivityRecap = "activity-recap";
        public const string Program = "program";

        public static bool IsKnown(string widget)
        {
            return widget == ActivityRecap || widget == Program;
        }

        public static readonly string[] Permissions = { "activity", "balances", "notify", "links" };
    }

    public sealed class AddonManifest
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
        public string Author { get; set; }
        public string Description { get; set; }
        public string ShortcutTitle { get; set; }
        public string ShortcutGlyph { get; set; }
        public string ShortcutUrl { get; set; }
        public List<AddonLink> Links { get; } = new List<AddonLink>();
        public List<AddonPage> Pages { get; } = new List<AddonPage>();
        public string FileName { get; set; }
        public string Directory { get; set; }
        public string ProgramCommand { get; set; }
        public List<string> ProgramArgs { get; } = new List<string>();
        public List<string> Permissions { get; } = new List<string>();
        public string Fingerprint { get; set; }
        public bool IsProgram => !string.IsNullOrEmpty(ProgramCommand) && !string.IsNullOrEmpty(Directory);
        public string CommandLine => ProgramCommand + (ProgramArgs.Count == 0 ? "" : " " + string.Join(" ", ProgramArgs));
        public bool HasShortcut => !string.IsNullOrEmpty(ShortcutUrl);
    }

    public static class AddonStore
    {
        private const long MaxFileBytes = 64 * 1024;
        private const int MaxAddons = 32;
        private static readonly Regex idPattern = new Regex("^[a-z0-9][a-z0-9._-]{0,47}$", RegexOptions.Compiled);

        public static string Folder
        {
            get { return Path.Combine(AppSettings.DataFolder, "addons"); }
        }

        public static IList<AddonManifest> Load()
        {
            var result = new List<AddonManifest>();
            try
            {
                if (!System.IO.Directory.Exists(Folder)) return result;
                foreach (var file in System.IO.Directory.GetFiles(Folder, "*.sillet").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(MaxAddons))
                {
                    var manifest = Read(file, null);
                    if (manifest != null && result.All(m => m.Id != manifest.Id)) result.Add(manifest);
                }
                foreach (var folder in System.IO.Directory.GetDirectories(Folder).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(MaxAddons))
                {
                    var file = Path.Combine(folder, "plugin.sillet");
                    if (!File.Exists(file) || result.Count >= MaxAddons) continue;
                    var manifest = Read(file, folder);
                    if (manifest != null && result.All(m => m.Id != manifest.Id)) result.Add(manifest);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return result;
        }

        public static string Fingerprint(AddonManifest manifest)
        {
            if (manifest.Fingerprint != null) return manifest.Fingerprint;
            try
            {
                using (var hash = SHA256.Create())
                {
                    var files = manifest.Directory == null
                        ? new[] { Path.Combine(Folder, manifest.FileName) }
                        : System.IO.Directory.GetFiles(manifest.Directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Take(400).ToArray();
                    foreach (var file in files)
                    {
                        var name = System.Text.Encoding.UTF8.GetBytes(manifest.Directory == null ? Path.GetFileName(file) : file.Substring(manifest.Directory.Length).Replace('\\', '/'));
                        hash.TransformBlock(name, 0, name.Length, null, 0);
                        var data = File.ReadAllBytes(file);
                        hash.TransformBlock(data, 0, data.Length, null, 0);
                    }
                    hash.TransformFinalBlock(new byte[0], 0, 0);
                    manifest.Fingerprint = BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                manifest.Fingerprint = "";
            }
            return manifest.Fingerprint;
        }

        public static AddonManifest ImportZip(string zipPath)
        {
            var staging = Path.Combine(Path.GetTempPath(), "sillet-plugin-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (new FileInfo(zipPath).Length > 30L * 1024 * 1024) return null;
                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    if (archive.Entries.Count > 400 || archive.Entries.Sum(e => e.Length) > 60L * 1024 * 1024) return null;
                    var root = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
                    foreach (var entry in archive.Entries)
                    {
                        if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\")) continue;
                        var target = Path.GetFullPath(Path.Combine(staging, entry.FullName));
                        if (!target.StartsWith(root, StringComparison.Ordinal)) return null;
                        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(target));
                        entry.ExtractToFile(target, true);
                    }
                }
                var folder = File.Exists(Path.Combine(staging, "plugin.sillet")) ? staging
                    : System.IO.Directory.GetDirectories(staging).FirstOrDefault(d => File.Exists(Path.Combine(d, "plugin.sillet")));
                if (folder == null) return null;
                var manifest = Read(Path.Combine(folder, "plugin.sillet"), folder);
                if (manifest == null) return null;
                var target2 = Path.Combine(Folder, manifest.Id);
                if (System.IO.Directory.Exists(target2)) System.IO.Directory.Delete(target2, true);
                System.IO.Directory.CreateDirectory(Folder);
                CopyFolder(folder, target2);
                return Read(Path.Combine(target2, "plugin.sillet"), target2);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                return null;
            }
            finally
            {
                try
                {
                    if (System.IO.Directory.Exists(staging)) System.IO.Directory.Delete(staging, true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }
            }
        }

        private static void CopyFolder(string source, string target)
        {
            System.IO.Directory.CreateDirectory(target);
            foreach (var file in System.IO.Directory.GetFiles(source)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            foreach (var folder in System.IO.Directory.GetDirectories(source)) CopyFolder(folder, Path.Combine(target, Path.GetFileName(folder)));
        }

        public static AddonManifest Import(string sourcePath)
        {
            try
            {
                if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return null;
                if (sourcePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return ImportZip(sourcePath);
                var manifest = Read(sourcePath, null);
                if (manifest == null || manifest.IsProgram) return null;
                System.IO.Directory.CreateDirectory(Folder);
                var target = Path.Combine(Folder, manifest.Id + ".sillet");
                File.Copy(sourcePath, target, true);
                manifest.FileName = Path.GetFileName(target);
                return manifest;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static bool Remove(AddonManifest manifest)
        {
            try
            {
                if (manifest.Directory != null)
                {
                    var root = Path.GetFullPath(Folder) + Path.DirectorySeparatorChar;
                    var folder = Path.GetFullPath(manifest.Directory);
                    if (!folder.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
                    if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
                    return true;
                }
                var target = Path.Combine(Folder, Path.GetFileName(manifest.FileName));
                if (File.Exists(target)) File.Delete(target);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public const string RecapId = "activity-recap";

        public static string RecapJson()
        {
            return "{\n  \"id\": \"activity-recap\",\n  \"name\": \"Activity recap\",\n  \"version\": \"1.0.0\",\n  \"author\": \"Raton team\",\n"
                + "  \"description\": \"A page in the sidebar that sums up everything you did with this wallet: sends, receives, swaps, busiest days, coins and networks\",\n"
                + "  \"pages\": [ { \"title\": \"My recap\", \"glyph\": \"\\uE9D9\", \"widget\": \"activity-recap\" } ]\n}\n";
        }

        public static bool InstallRecap()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, RecapId + ".sillet"), RecapJson());
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static string Example()
        {
            return "{\n  \"id\": \"hello-sillet\",\n  \"name\": \"Hello Sillet\",\n  \"version\": \"1.0.0\",\n  \"author\": \"you\",\n"
                + "  \"description\": \"A shortcut to your favorite site in the sidebar\",\n"
                + "  \"shortcut\": { \"title\": \"My site\", \"glyph\": \"\\uE774\", \"url\": \"https://example.com\" },\n"
                + "  \"links\": [ { \"title\": \"Docs\", \"url\": \"https://example.com/docs\" } ]\n}\n";
        }

        public static bool IsSafeUrl(string url)
        {
            Uri parsed;
            return !string.IsNullOrWhiteSpace(url) && url.Length <= 300 && Uri.TryCreate(url, UriKind.Absolute, out parsed) && parsed.Scheme == Uri.UriSchemeHttps;
        }

        private static AddonManifest Read(string file, string folder)
        {
            try
            {
                if (new FileInfo(file).Length > MaxFileBytes) return null;
                var root = JsonValue.Parse(File.ReadAllText(file));
                if (root == null || !root.IsObject) return null;
                var id = (JsonFileStore.Text(root, "id") ?? "").Trim().ToLowerInvariant();
                var name = (JsonFileStore.Text(root, "name") ?? "").Trim();
                if (!idPattern.IsMatch(id) || name.Length == 0) return null;
                var manifest = new AddonManifest
                {
                    Id = id,
                    Name = Cut(name, 40),
                    Version = Cut(JsonFileStore.Text(root, "version") ?? "", 16),
                    Author = Cut(JsonFileStore.Text(root, "author") ?? "", 40),
                    Description = Cut(JsonFileStore.Text(root, "description") ?? "", 240),
                    FileName = Path.GetFileName(file),
                    Directory = folder,
                };
                JsonValue program;
                if (folder != null && root.TryGet("program", out program) && program.IsObject)
                {
                    var command = (JsonFileStore.Text(program, "command") ?? "").Trim();
                    if (IsSafeCommand(command, folder))
                    {
                        manifest.ProgramCommand = command;
                        JsonValue args;
                        if (program.TryGet("args", out args) && args.IsArray)
                            foreach (var arg in args.Items.Take(16))
                                if (arg.IsString && arg.AsString().Length <= 200) manifest.ProgramArgs.Add(arg.AsString());
                    }
                }
                JsonValue permissions;
                if (root.TryGet("permissions", out permissions) && permissions.IsArray)
                    foreach (var item in permissions.Items.Take(8))
                        if (item.IsString && Array.IndexOf(AddonWidgets.Permissions, item.AsString()) >= 0 && !manifest.Permissions.Contains(item.AsString())) manifest.Permissions.Add(item.AsString());
                JsonValue shortcut;
                if (root.TryGet("shortcut", out shortcut) && shortcut.IsObject)
                {
                    var url = JsonFileStore.Text(shortcut, "url");
                    if (IsSafeUrl(url))
                    {
                        manifest.ShortcutUrl = url;
                        manifest.ShortcutTitle = Cut(JsonFileStore.Text(shortcut, "title") ?? name, 24);
                        var glyph = JsonFileStore.Text(shortcut, "glyph");
                        manifest.ShortcutGlyph = string.IsNullOrEmpty(glyph) ? "\uE774" : Cut(glyph, 2);
                    }
                }
                JsonValue pages;
                if (root.TryGet("pages", out pages) && pages.IsArray)
                    foreach (var item in pages.Items.Take(3))
                    {
                        if (!item.IsObject) continue;
                        var widget = JsonFileStore.Text(item, "widget");
                        if (!AddonWidgets.IsKnown(widget) || (widget == AddonWidgets.Program && !manifest.IsProgram)) continue;
                        var glyph = JsonFileStore.Text(item, "glyph");
                        var pageId = (JsonFileStore.Text(item, "id") ?? "main").Trim().ToLowerInvariant();
                        if (!idPattern.IsMatch(pageId)) continue;
                        manifest.Pages.Add(new AddonPage(pageId, Cut(JsonFileStore.Text(item, "title") ?? name, 24), string.IsNullOrEmpty(glyph) ? "\uE9D9" : Cut(glyph, 2), widget));
                    }
                JsonValue links;
                if (root.TryGet("links", out links) && links.IsArray)
                    foreach (var item in links.Items.Take(8))
                    {
                        if (!item.IsObject) continue;
                        var url = JsonFileStore.Text(item, "url");
                        if (!IsSafeUrl(url)) continue;
                        manifest.Links.Add(new AddonLink(Cut(JsonFileStore.Text(item, "title") ?? url, 40), url));
                    }
                return manifest;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException || ex is InvalidOperationException)
            {
                return null;
            }
        }

        private static readonly Regex commandPattern = new Regex("^[A-Za-z0-9._-]{1,40}$", RegexOptions.Compiled);

        private static bool IsSafeCommand(string command, string folder)
        {
            if (command.Length == 0 || command.Length > 120) return false;
            if (commandPattern.IsMatch(command)) return true;
            try
            {
                var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
                return Path.GetFullPath(Path.Combine(folder, command)).StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException)
            {
                return false;
            }
        }

        private static string Cut(string text, int length)
        {
            text = (text ?? "").Trim();
            return text.Length <= length ? text : text.Substring(0, length);
        }
    }
}
