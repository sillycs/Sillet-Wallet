// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Sillet.Chains.Utxo;

namespace Sillet.Hardware
{
    public sealed class DeviceAddressResult
    {
        public DeviceAddressResult(string group, string address)
        {
            Group = group;
            Address = address;
        }

        public string Group { get; }
        public string Address { get; }
    }

    public static class LedgerImport
    {
        private static readonly string[] AllGroups = { "evm", "solana", "tron", "bitcoin", "litecoin", "dogecoin", "bitcoincash", "xrp", "ton", "sui", "cosmos" };

        public static string GroupOf(string appName)
        {
            if (string.IsNullOrEmpty(appName)) return null;
            switch (appName.Trim().ToLowerInvariant())
            {
                case "ethereum": return "evm";
                case "solana": return "solana";
                case "tron": return "tron";
                case "bitcoin": return "bitcoin";
                case "litecoin": return "litecoin";
                case "dogecoin": return "dogecoin";
                case "bitcoin cash": return "bitcoincash";
                case "xrp": return "xrp";
                case "ton": return "ton";
                case "sui": return "sui";
                case "cosmos": return "cosmos";
                default: return null;
            }
        }

        public static string AppNameOf(string group)
        {
            switch (group)
            {
                case "evm": return "Ethereum";
                case "solana": return "Solana";
                case "tron": return "TRON";
                case "bitcoin": return "Bitcoin";
                case "litecoin": return "Litecoin";
                case "dogecoin": return "Dogecoin";
                case "bitcoincash": return "Bitcoin Cash";
                case "xrp": return "XRP";
                case "ton": return "TON";
                case "sui": return "Sui";
                case "cosmos": return "Cosmos";
                default: return group;
            }
        }

        public static async Task<DeviceAddressResult> ReadAsync(ILedgerTransport device, string group, CancellationToken ct)
        {
            switch (group)
            {
                case "evm": return new DeviceAddressResult(group, (await LedgerEthereum.GetAddressAsync(device, LedgerEthereum.DefaultPath, ct)).Address);
                case "solana": return new DeviceAddressResult(group, (await LedgerSolana.GetAddressAsync(device, LedgerSolana.DefaultPath, ct)).Address);
                case "tron": return new DeviceAddressResult(group, (await LedgerTron.GetAddressAsync(device, LedgerTron.DefaultPath, ct)).Address);
                case "xrp": return new DeviceAddressResult(group, (await LedgerXrp.GetAddressAsync(device, LedgerXrp.DefaultPath, ct)).Address);
                case "ton": return new DeviceAddressResult(group, (await LedgerTon.GetAddressAsync(device, LedgerTon.DefaultPath, ct)).Address);
                case "sui": return new DeviceAddressResult(group, (await LedgerSui.GetAddressAsync(device, LedgerSui.DefaultPath, ct)).Address);
                case "cosmos": return new DeviceAddressResult(group, (await LedgerCosmos.GetAddressAsync(device, LedgerCosmos.DefaultPath, "cosmos", ct)).Address);
                case "bitcoin": return await ReadUtxoAsync(device, group, new BitcoinChain(), ct);
                case "litecoin": return await ReadUtxoAsync(device, group, new LitecoinChain(), ct);
                case "dogecoin": return await ReadUtxoAsync(device, group, new DogecoinChain(), ct);
                case "bitcoincash": return await ReadUtxoAsync(device, group, new BitcoinCashChain(), ct);
                default: throw new LedgerException("This network can't be read from your Ledger");
            }
        }

        private static async Task<DeviceAddressResult> ReadUtxoAsync(ILedgerTransport device, string group, UtxoChain chain, CancellationToken ct)
        {
            var publicKey = await LedgerBitcoin.GetPublicKeyAsync(device, chain.DerivationPath, chain.Name, ct);
            return new DeviceAddressResult(group, chain.AddressFromPublicKey(publicKey));
        }

        public static async Task<DeviceAddressResult> ReadOpenAppAsync(ILedgerTransport device, CancellationToken ct)
        {
            var info = await LedgerDashboard.GetAppAsync(device, ct);
            var group = info == null ? null : GroupOf(info.Name);
            if (group != null) return await ReadAsync(device, group, ct);
            LedgerException last = null;
            foreach (var candidate in AllGroups)
            {
                try
                {
                    return await ReadAsync(device, candidate, ct);
                }
                catch (LedgerException e) when (e.AppNotOpen)
                {
                    last = e;
                }
            }
            throw last ?? new LedgerException("Open the app of the coin you want on your Ledger and try again", 0x6D00);
        }
    }
}
