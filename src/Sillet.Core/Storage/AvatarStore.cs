// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sillet.Storage
{
    public static class AvatarStore
    {
        public const int MaxBytes = 3 * 1024 * 1024;
        public const int MaxBackdropBytes = 12 * 1024 * 1024;
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
        private static readonly object Gate = new object();

        public static string Folder { get; set; }

        public static string PathFor(string id)
        {
            if (string.IsNullOrEmpty(Folder) || string.IsNullOrEmpty(id)) return null;
            lock (Gate)
            {
                string cached;
                if (Cache.TryGetValue(id, out cached)) return cached;
                string found = null;
                try
                {
                    if (Directory.Exists(Folder))
                        found = Directory.GetFiles(Folder, id + "-*.img").OrderByDescending(f => f, StringComparer.Ordinal).FirstOrDefault();
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                Cache[id] = found;
                return found;
            }
        }

        public static bool IsImage(byte[] data)
        {
            if (data == null || data.Length < 16 || data.Length > MaxBytes) return false;
            bool png = data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47;
            bool jpeg = data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF;
            return png || jpeg;
        }

        public static bool IsGif(byte[] data)
        {
            return data != null && data.Length >= 16 && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38;
        }

        public static bool IsBackdropImage(byte[] data)
        {
            if (data == null || data.Length < 16 || data.Length > MaxBackdropBytes) return false;
            bool png = data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47;
            bool jpeg = data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF;
            return png || jpeg || IsGif(data);
        }

        public static bool SaveBackdrop(string id, byte[] data)
        {
            if (!IsBackdropImage(data)) return false;
            return Write(id, data);
        }

        public static bool Save(string id, byte[] data)
        {
            if (!IsImage(data)) return false;
            return Write(id, data);
        }

        private static bool Write(string id, byte[] data)
        {
            if (string.IsNullOrEmpty(Folder) || string.IsNullOrEmpty(id)) return false;
            try
            {
                Directory.CreateDirectory(Folder);
                Remove(id);
                File.WriteAllBytes(Path.Combine(Folder, id + "-" + DateTime.UtcNow.Ticks + ".img"), data);
                lock (Gate) Cache.Remove(id);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static void Remove(string id)
        {
            if (string.IsNullOrEmpty(Folder) || string.IsNullOrEmpty(id)) return;
            try
            {
                if (Directory.Exists(Folder))
                    foreach (var file in Directory.GetFiles(Folder, id + "-*.img")) File.Delete(file);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            lock (Gate) Cache.Remove(id);
        }
    }
}
