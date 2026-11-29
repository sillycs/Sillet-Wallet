// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Text.RegularExpressions;

namespace Sillet.WalletConnect
{
    // A payment request from another app or a web page:
    //   sillet://send?chain=bitcoin&to=<address>&amount=0.001
    //   sillet://send?chain=ethereum&symbol=USDC&to=0x...&amount=25
    // It only fills in the Send screen. The person always reviews it and confirms it in Sillet
    public sealed class SilletSendLink
    {
        public string Chain { get; set; }
        public string Symbol { get; set; }
        public string To { get; set; }
        public string Amount { get; set; }
    }

    public static class SilletLinks
    {
        private static readonly Regex Name = new Regex("^[a-z0-9\\-]{2,30}$", RegexOptions.Compiled);
        private static readonly Regex SymbolText = new Regex("^[A-Za-z0-9\\.\\-]{1,12}$", RegexOptions.Compiled);
        private static readonly Regex AddressText = new Regex("^[A-Za-z0-9:\\-_\\.]{14,120}$", RegexOptions.Compiled);
        private static readonly Regex AmountText = new Regex("^[0-9]{1,15}(\\.[0-9]{1,18})?$", RegexOptions.Compiled);

        // Any link Sillet knows how to open: a WalletConnect link or a send link. Returns the text to hand over, or null
        public static string Accept(string input)
        {
            var wc = WalletConnectLinks.Extract(input);
            if (wc != null) return wc;
            return ParseSend(input) == null ? null : input.Trim();
        }

        public static string FromArguments(string[] args)
        {
            if (args == null) return null;
            foreach (var a in args)
            {
                var link = Accept(a);
                if (link != null) return link;
            }
            return null;
        }

        public static SilletSendLink ParseSend(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var text = input.Trim();
            if (text.Length > 600) return null;
            string rest;
            if (text.StartsWith("sillet://", StringComparison.OrdinalIgnoreCase)) rest = text.Substring(9);
            else if (text.StartsWith("https://raton.fun/wallet/send", StringComparison.OrdinalIgnoreCase)) rest = text.Substring(text.IndexOf("/send", StringComparison.OrdinalIgnoreCase) + 1);
            else return null;
            rest = rest.TrimStart('/');
            if (!rest.StartsWith("send", StringComparison.OrdinalIgnoreCase)) return null;
            var q = rest.IndexOf('?');
            if (q < 0) return null;

            var link = new SilletSendLink();
            foreach (var pair in rest.Substring(q + 1).Split('&'))
            {
                var eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                var key = pair.Substring(0, eq).ToLowerInvariant();
                var value = Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' ')).Trim();
                switch (key)
                {
                    case "chain": if (Name.IsMatch(value.ToLowerInvariant())) link.Chain = value.ToLowerInvariant(); break;
                    case "symbol": if (SymbolText.IsMatch(value)) link.Symbol = value; break;
                    case "to": if (AddressText.IsMatch(value)) link.To = value; break;
                    case "amount": if (AmountText.IsMatch(value)) link.Amount = value; break;
                }
            }
            return link.Chain != null && link.To != null ? link : null;
        }
    }
}
