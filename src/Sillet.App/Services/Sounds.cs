// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;

namespace Sillet.App.Services
{
    public static class Sounds
    {
        public const string Favorite = "favorite";
        public const string Unlocked = "unlocked";
        public const string Error = "error";
        public const string Updated = "updated";
        public const string Payment = "payment";

        public static Action<string> Player { get; set; }
        public static Action<string> Voice { get; set; }

        public static Func<bool> Enabled { get; set; }

        public static Action<string> Preloader { get; set; }

        public static readonly string[] TalkSounds = { "sfx_blobtalk1", "sfx_blobtalk2", "sfx_blobtalk3", "sfx_blobtalk4", "sfx_blobtalk5" };

        public static readonly string[] All = { Favorite, Unlocked, Error, Updated, Payment, "sfx_blobtalk1", "sfx_blobtalk2", "sfx_blobtalk3", "sfx_blobtalk4", "sfx_blobtalk5" };

        public static void PlayFree(string name)
        {
            var player = Voice ?? Player;
            if (player == null) return;
            var enabled = Enabled;
            if (enabled != null && !enabled()) return;
            try
            {
                player(name);
            }
            catch (Exception)
            {
            }
        }

        public static void Preload()
        {
            var preloader = Preloader;
            if (preloader == null) return;
            foreach (var name in All)
            {
                try
                {
                    preloader(name);
                }
                catch (Exception)
                {
                }
            }
        }

        private static readonly Dictionary<string, DateTime> Last = new Dictionary<string, DateTime>();

        public static void Play(string name)
        {
            var player = Player;
            if (player == null) return;
            var enabled = Enabled;
            if (enabled != null && !enabled()) return;
            lock (Last)
            {
                DateTime when;
                var now = DateTime.UtcNow;
                if (Last.TryGetValue(name, out when) && now - when < TimeSpan.FromMilliseconds(1200)) return;
                Last[name] = now;
            }
            try
            {
                player(name);
            }
            catch (Exception)
            {
            }
        }
    }
}
