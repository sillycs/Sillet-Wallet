// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Sillet.Storage;

namespace Sillet.App.Services
{
    public static class Installer
    {
        public static string InstallFolder
        {
            get
            {
                var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
                return Path.Combine(root, "Programs", "Sillet");
            }
        }

        public static string InstalledPath
        {
            get { return Path.Combine(InstallFolder, "Sillet.exe"); }
        }

        public static bool ShouldOffer(string currentPath, string[] args)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            if (string.IsNullOrEmpty(currentPath) || Debugger.IsAttached) return false;
            if (Array.IndexOf(args, "--background") >= 0) return false;
            var full = Path.GetFullPath(currentPath);
            if (full.IndexOf(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) >= 0 || full.IndexOf(@"\obj\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (string.Equals(full, Path.GetFullPath(InstalledPath), StringComparison.OrdinalIgnoreCase)) return false;
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(programFiles) && full.StartsWith(programFiles, StringComparison.OrdinalIgnoreCase)) return false;
            return string.IsNullOrEmpty(AppSettings.Load().InstallChoice);
        }

        public static string CurrentPath
        {
            get
            {
                var viaProcess = UpdateService.RestartPath;
                if (!string.IsNullOrEmpty(viaProcess)) return viaProcess;
                foreach (var assembly in new[] { Assembly.GetEntryAssembly(), Assembly.GetExecutingAssembly() })
                {
                    if (assembly == null) continue;
                    var path = assembly.Location;
                    if (!string.IsNullOrEmpty(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path)) return path;
                }
                return null;
            }
        }

        public static bool Available
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        public static bool IsInstalledCopy(string currentPath)
        {
            if (string.IsNullOrEmpty(currentPath)) return false;
            return string.Equals(Path.GetFullPath(currentPath), Path.GetFullPath(InstalledPath), StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasWallet
        {
            get { return Vault.Exists(); }
        }

        public static void Remember(string choice)
        {
            var settings = AppSettings.Load();
            settings.InstallChoice = choice;
            settings.Save();
        }

        public static string Apply(string currentPath, bool moveToUserFolder, bool desktopShortcut, bool startMenuShortcut)
        {
            if (string.IsNullOrEmpty(currentPath) || !File.Exists(currentPath)) throw new FileNotFoundException("Sillet could not find its own file");
            var target = currentPath;
            if (moveToUserFolder && !IsInstalledCopy(currentPath))
            {
                Directory.CreateDirectory(InstallFolder);
                File.Copy(currentPath, InstalledPath, true);
                target = InstalledPath;
            }
            if (desktopShortcut) CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sillet.lnk"), target);
            if (startMenuShortcut) CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Sillet.lnk"), target);
            return target;
        }

        public static void LaunchInstalledAndRemoveOriginal(string originalPath, string installedPath)
        {
            var command = "/c ping -n 3 127.0.0.1 >nul & del /f /q \"" + originalPath + "\" & start \"\" \"" + installedPath + "\"";
            Process.Start(new ProcessStartInfo("cmd.exe", command) { CreateNoWindow = true, UseShellExecute = false });
        }

        private static void CreateShortcut(string linkPath, string targetPath)
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("Shortcuts are not available");
            var shell = Activator.CreateInstance(shellType);
            var link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
            var linkType = link.GetType();
            linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { targetPath });
            linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(targetPath) });
            linkType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { targetPath + ",0" });
            linkType.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { "Sillet" });
            linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }
    }
}
