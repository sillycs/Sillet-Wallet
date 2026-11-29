// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
// A wallet driven by tests/wc-interop.cjs: it pairs with the official JavaScript WalletConnect app and answers it
using System;
using System.IO;
using System.Threading.Tasks;
using Sillet.Net;
using Sillet.WalletConnect;

namespace Sillet.WcInterop
{
    internal sealed class Prompts : IWcPrompts
    {
        public Task<bool> ConfirmConnectAsync(WcConnectPrompt p)
        {
            Console.WriteLine("PROMPT connect " + p.Peer.Name + " | " + string.Join(",", p.Networks) + " | " + p.Account);
            foreach (var d in p.Details) Console.WriteLine("DETAIL " + d);
            return Task.FromResult(true);
        }

        public Task<bool> ConfirmMessageAsync(WcMessagePrompt p)
        {
            Console.WriteLine("PROMPT message " + (p.IsTypedData ? "typed" : "text") + " warnings=" + p.Warnings.Count + " " + p.Network);
            return Task.FromResult(!(p.IsTypedData && p.Text.StartsWith("Reject")));
        }

        public Task<bool> ConfirmTransactionAsync(WcTransactionPrompt p)
        {
            Console.WriteLine("PROMPT tx " + p.Amount + " to " + p.To + " warnings=" + p.Warnings.Count + " " + p.Network);
            Console.WriteLine("DATA " + (p.Data ?? "").Replace("\n", " / "));
            foreach (var w in p.Warnings) Console.WriteLine("WARNING " + w);
            return Task.FromResult(true);
        }
    }

    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            // payment links: only well formed ones are read
            var ok = SilletLinks.ParseSend("sillet://send?chain=bitcoin&to=bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4&amount=0.001");
            if (ok == null || ok.Chain != "bitcoin" || ok.Amount != "0.001" || ok.Symbol != null) throw new Exception("send link not read");
            var token = SilletLinks.ParseSend("sillet://send?chain=ethereum&symbol=USDC&to=0xc3633a27A75FD4AE7ddEdbb01C5Ba8703bd8D4d5&amount=25");
            if (token == null || token.Symbol != "USDC") throw new Exception("token link not read");
            if (SilletLinks.ParseSend("sillet://send?chain=bitcoin&to=bad") != null) throw new Exception("short address accepted");
            if (SilletLinks.ParseSend("sillet://send?chain=bitcoin&to=bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4&amount=1e9").Amount != null) throw new Exception("odd amount accepted");
            if (SilletLinks.ParseSend("https://evil.example/wallet/send?chain=bitcoin&to=bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4") != null) throw new Exception("foreign link accepted");
            Console.WriteLine("LINKS OK");

            var relay = args[0];
            var uri = args[1];
            var rpc = args[2];
            var dir = Path.Combine(Path.GetTempPath(), "wc-interop-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            Endpoints.Load("ethereum=" + rpc);
            var wallet = new WalletManager(Path.Combine(dir, "vault.json"));
            wallet.Create("test test test test test test test test test test test junk", "password-123");
            wallet.Unlock("password-123");
            var service = new WalletConnectService("0123456789abcdef0123456789abcdef", Path.Combine(dir, "wc.json"), relay);
            var bridge = new WcWalletBridge(wallet, new Prompts(), service);
            service.Problem += t => Console.WriteLine("PROBLEM " + t);
            service.SessionsChanged += () => Console.WriteLine("SESSIONS " + service.Sessions.Count);
            await service.StartAsync();
            await service.PairAsync(uri);
            Console.WriteLine("READY");
            // more links can arrive on standard input, one per line
            var more = Task.Run(async () =>
            {
                string line;
                while ((line = Console.In.ReadLine()) != null)
                {
                    try { await service.PairAsync(line.Trim()); Console.WriteLine("READY"); }
                    catch (Exception e) { Console.WriteLine("PROBLEM " + e.Message); }
                }
            });
            var until = DateTime.UtcNow.AddSeconds(240);
            while (DateTime.UtcNow < until) await Task.Delay(200);
            return 0;
        }
    }
}
