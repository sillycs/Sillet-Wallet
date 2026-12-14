// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using Sillet.Core;

namespace Sillet.App.Services
{
    public static class SwapFee
    {
        public const decimal Percent = 0.5m;

        private static readonly string evmAddress = "0x552c7A6d28a259964f5A184916785E8a2c09ef6A";

        private static readonly string[] evmChains =
        {
            "ethereum", "arbitrum", "optimism", "base", "polygon", "bsc", "avalanche", "kaia", "linea", "blast", "gnosis"
        };

        private static readonly Dictionary<string, string> otherAddresses = new Dictionary<string, string>
        {
            { "bitcoin", "bc1qhymg07q6mat7w3p7r8lcah4nqwcaga52kapfh4" },
            { "litecoin", "ltc1qrmw0fw47l2jyrmrda98526f76gq4ac7q3dpz3u" },
            { "bitcoincash", "bitcoincash:qqr0wj33pz9qfaadl933krtcnpwzrynkgc5xstt2pw" },
            { "dogecoin", "DSL1bDNkgzeGkyvsR7fHfiJmbkSGY3SZHi" },
            { "tron", "TKcwDYAse7cZ6vgbS5RBauyFTbc1fGpQcL" },
            { "solana", "GTV1j2ZeQJftnCmsnz79rfu1CezYLgUtETxoiqLUHmn6" },
            { "xrp", "rBqTzp4WUVzhip8k1QT9w1cY1wdtnixiSd" },
            { "ton", "UQAin8_pEpuaZ_cpxukaw0QSKI_fzZBjniHMQzIDLQ3GGVVT" },
            { "sui", "0xa9aca29598a9db5162c49b05acf893b629138be4b0a068932685d06997ddf2f9" },
            { "cosmos", "cosmos1ft9ftxrhx8jfsw4uv48e96fqfakhpkc2ljhq6m" },
        };

        public static string PercentText
        {
            get { return Percent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }
        }

        public static string AddressFor(IChain chain)
        {
            if (chain == null) return null;
            string address = null;
            if (Array.IndexOf(evmChains, chain.Id) >= 0) address = evmAddress;
            else otherAddresses.TryGetValue(chain.Id, out address);
            if (string.IsNullOrWhiteSpace(address)) return null;
            address = address.Trim();
            return chain.IsValidAddress(address) ? address : null;
        }

        public static decimal RoundDown(decimal value, int decimals)
        {
            var scale = (decimal)Math.Pow(10, Math.Min(Math.Max(decimals, 0), 18));
            return Math.Floor(value * scale) / scale;
        }

        public static decimal AmountFor(IChain chain, Asset asset, decimal swapAmount)
        {
            if (AddressFor(chain) == null || swapAmount <= 0) return 0;
            return RoundDown(swapAmount * Percent / 100m, asset.Decimals);
        }
    }
}
