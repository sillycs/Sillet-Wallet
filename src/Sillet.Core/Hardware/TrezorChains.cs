// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Sillet.Chains.Evm;
using Sillet.Chains.Utxo;
using Sillet.Crypto;
using Sillet.Encoding;

namespace Sillet.Hardware
{
    public static class TrezorEthereum
    {
        public const string DefaultPath = "m/44'/60'/0'/0/0";

        public static async Task<string> GetAddressAsync(TrezorSession session, string path, CancellationToken ct)
        {
            var request = new PbWriter().Path(1, TrezorPath.Parse(path)).Bool(2, false);
            var reply = await session.CallAsync(56, request.ToArray(), ct);
            if (reply.Type != 57) throw new TrezorException("The Trezor answered in an unexpected way");
            var answer = new PbReader(reply.Payload);
            var text = answer.Text(2);
            if (!string.IsNullOrEmpty(text)) return text.StartsWith("0x") ? text : "0x" + text;
            var raw = answer.Blob(1);
            if (raw == null || raw.Length != 20) throw new TrezorException("The Trezor returned an address that could not be read");
            return "0x" + Hex.Encode(raw);
        }

        public static async Task<EcdsaSignature> SignAsync(TrezorSession session, string path, EvmTransaction tx, CancellationToken ct)
        {
            var data = tx.Data ?? new byte[0];
            int firstLength = Math.Min(1024, data.Length);
            var first = Bytes.Slice(data, 0, firstLength);
            var request = new PbWriter().Path(1, TrezorPath.Parse(path));
            int type;
            if (tx.IsEip1559)
            {
                type = 452;
                request.Blob(2, BigInts.ToUnsignedBigEndian(tx.Nonce));
                request.Blob(3, BigInts.ToUnsignedBigEndian(tx.MaxFeePerGas.Value));
                request.Blob(4, BigInts.ToUnsignedBigEndian(tx.MaxPriorityFeePerGas));
                request.Blob(5, BigInts.ToUnsignedBigEndian(tx.GasLimit));
                if (tx.To != null && tx.To.Length > 0) request.Text(6, "0x" + Hex.Encode(tx.To));
                request.Blob(7, BigInts.ToUnsignedBigEndian(tx.Value));
                if (firstLength > 0) request.Blob(8, first);
                request.Varint(9, (ulong)data.Length);
                request.Varint(10, (ulong)tx.ChainId);
            }
            else
            {
                type = 58;
                request.Blob(2, BigInts.ToUnsignedBigEndian(tx.Nonce));
                request.Blob(3, BigInts.ToUnsignedBigEndian(tx.GasPrice));
                request.Blob(4, BigInts.ToUnsignedBigEndian(tx.GasLimit));
                if (tx.To != null && tx.To.Length > 0) request.Text(11, "0x" + Hex.Encode(tx.To));
                request.Blob(6, BigInts.ToUnsignedBigEndian(tx.Value));
                if (firstLength > 0) request.Blob(7, first);
                request.Varint(8, (ulong)data.Length);
                request.Varint(9, (ulong)tx.ChainId);
            }
            var reply = await session.CallAsync(type, request.ToArray(), ct);
            int offset = firstLength;
            while (true)
            {
                if (reply.Type != 59) throw new TrezorException("The Trezor answered in an unexpected way");
                var answer = new PbReader(reply.Payload);
                if (answer.Has(3) && answer.Has(4))
                {
                    var r = Pad(answer.Blob(3));
                    var s = Pad(answer.Blob(4));
                    long v = (long)answer.Varint(2, 0);
                    long recovery = tx.IsEip1559 ? v : (v >= 35 ? v - (tx.ChainId * 2 + 35) : v - 27);
                    if (recovery != 0 && recovery != 1) throw new TrezorException("The Trezor returned a signature that could not be read");
                    return new EcdsaSignature(r, s, (int)recovery);
                }
                int needed = (int)answer.Varint(1, 0);
                if (needed <= 0 || offset + needed > data.Length) throw new TrezorException("The Trezor asked for data that does not exist");
                var chunk = Bytes.Slice(data, offset, needed);
                offset += needed;
                reply = await session.CallAsync(60, new PbWriter().Blob(1, chunk).ToArray(), ct);
            }
        }

        private static byte[] Pad(byte[] value)
        {
            if (value == null) throw new TrezorException("The Trezor returned a signature that could not be read");
            if (value.Length == 32) return value;
            if (value.Length > 32) return Bytes.TakeLast(value, 32);
            var padded = new byte[32];
            Buffer.BlockCopy(value, 0, padded, 32 - value.Length, value.Length);
            return padded;
        }
    }

    public static class TrezorRipple
    {
        public const string DefaultPath = "m/44'/144'/0'/0/0";

        public static async Task<string> GetAddressAsync(TrezorSession session, string path, CancellationToken ct)
        {
            var request = new PbWriter().Path(1, TrezorPath.Parse(path)).Bool(2, false);
            var reply = await session.CallAsync(400, request.ToArray(), ct);
            if (reply.Type != 401) throw new TrezorException("The Trezor answered in an unexpected way");
            var address = new PbReader(reply.Payload).Text(1);
            if (string.IsNullOrEmpty(address)) throw new TrezorException("The Trezor returned an address that could not be read");
            return address;
        }

        public static async Task<byte[][]> SignAsync(TrezorSession session, string path, ulong drops, ulong fee, uint flags, uint sequence, uint lastLedger, string destination, uint? tag, CancellationToken ct)
        {
            var payment = new PbWriter().Varint(1, drops).Text(2, destination);
            if (tag != null) payment.Varint(3, tag.Value);
            var request = new PbWriter().Path(1, TrezorPath.Parse(path)).Varint(2, fee).Varint(3, flags).Varint(4, sequence).Varint(5, lastLedger).Message(6, payment);
            var reply = await session.CallAsync(402, request.ToArray(), ct);
            if (reply.Type != 403) throw new TrezorException("The Trezor answered in an unexpected way");
            var answer = new PbReader(reply.Payload);
            var signature = answer.Blob(1);
            var serialized = answer.Blob(2);
            if (signature == null || serialized == null) throw new TrezorException("The Trezor returned a signature that could not be read");
            return new[] { signature, serialized };
        }

        public static byte[] FindPublicKey(byte[] serialized, byte[] accountId)
        {
            for (int i = 0; i + 35 <= serialized.Length; i++)
            {
                if (serialized[i] != 0x73 || serialized[i + 1] != 0x21) continue;
                if (serialized[i + 2] != 0x02 && serialized[i + 2] != 0x03) continue;
                var candidate = Bytes.Slice(serialized, i + 2, 33);
                if (Bytes.Equal(Hashes.Hash160(candidate), accountId)) return candidate;
            }
            return null;
        }
    }

    public static class TrezorSolana
    {
        public const string DefaultPath = "m/44'/501'/0'/0'";

        public static async Task<string> GetAddressAsync(TrezorSession session, string path, CancellationToken ct)
        {
            var request = new PbWriter().Path(1, TrezorPath.Parse(path)).Bool(2, false);
            var reply = await session.CallAsync(902, request.ToArray(), ct);
            if (reply.Type != 903) throw new TrezorException("The Trezor answered in an unexpected way");
            var address = new PbReader(reply.Payload).Text(1);
            if (string.IsNullOrEmpty(address)) throw new TrezorException("The Trezor returned an address that could not be read");
            return address;
        }

        public static async Task<byte[]> SignAsync(TrezorSession session, string path, byte[] message, CancellationToken ct)
        {
            var request = new PbWriter().Path(1, TrezorPath.Parse(path)).Blob(2, message);
            var reply = await session.CallAsync(904, request.ToArray(), ct);
            if (reply.Type != 905) throw new TrezorException("The Trezor answered in an unexpected way");
            var signature = new PbReader(reply.Payload).Blob(1);
            if (signature == null || signature.Length != 64) throw new TrezorException("The Trezor returned a signature that could not be read");
            return signature;
        }
    }

    public sealed class TrezorBitcoinRequest
    {
        public string Coin;
        public string Path;
        public bool Segwit;
        public uint Version;
        public uint Sequence;
        public uint LockTime;
        public IList<Utxo> Inputs;
        public IList<TxOutput> Outputs;
        public Func<byte[], string> AddressOf;
        public Dictionary<string, byte[]> Previous;
    }

    public sealed class TrezorBitcoinResult
    {
        public List<byte[]> Signatures = new List<byte[]>();
        public byte[] Serialized = new byte[0];
    }

    public static class TrezorBitcoin
    {
        public static string CoinName(string chainId)
        {
            switch (chainId)
            {
                case "bitcoin": return "Bitcoin";
                case "litecoin": return "Litecoin";
                case "dogecoin": return "Dogecoin";
                case "bitcoincash": return "Bcash";
                default: throw new TrezorException("This network can't be signed with your Trezor here yet");
            }
        }

        public static async Task<byte[]> GetPublicKeyAsync(TrezorSession session, string path, string coin, bool segwit, CancellationToken ct)
        {
            var request = new PbWriter().Path(1, TrezorPath.Parse(path)).Bool(3, false).Text(4, coin).Varint(5, segwit ? 3UL : 0UL);
            var reply = await session.CallAsync(11, request.ToArray(), ct);
            if (reply.Type != 12) throw new TrezorException("The Trezor answered in an unexpected way");
            var node = new PbReader(reply.Payload).Message(1);
            var key = node == null ? null : node.Blob(6);
            if (key == null || key.Length != 33) throw new TrezorException("The Trezor returned a key that could not be read");
            return key;
        }

        private static uint ReadUInt(byte[] littleEndian)
        {
            return (uint)(littleEndian[0] | (littleEndian[1] << 8) | (littleEndian[2] << 16) | (littleEndian[3] << 24));
        }

        private static ulong ReadULong(byte[] littleEndian)
        {
            ulong value = 0;
            for (int i = 7; i >= 0; i--) value = (value << 8) | littleEndian[i];
            return value;
        }

        private static byte[] Reversed(byte[] value)
        {
            var copy = (byte[])value.Clone();
            Array.Reverse(copy);
            return copy;
        }

        public static async Task<TrezorBitcoinResult> SignAsync(TrezorSession session, TrezorBitcoinRequest request, CancellationToken ct)
        {
            var path = TrezorPath.Parse(request.Path);
            var start = new PbWriter()
                .Varint(1, (ulong)request.Outputs.Count)
                .Varint(2, (ulong)request.Inputs.Count)
                .Text(3, request.Coin)
                .Varint(4, request.Version)
                .Varint(5, request.LockTime);
            var parsed = new Dictionary<string, LedgerPreviousTx>();
            var result = new TrezorBitcoinResult();
            var signatures = new byte[request.Inputs.Count][];
            var serialized = new MemoryStream();
            var reply = await session.CallAsync(15, start.ToArray(), ct);
            while (true)
            {
                if (reply.Type != 21) throw new TrezorException("The Trezor answered in an unexpected way");
                var answer = new PbReader(reply.Payload);
                var progress = answer.Message(3);
                if (progress != null)
                {
                    var signature = progress.Blob(2);
                    if (signature != null)
                    {
                        int position = (int)progress.Varint(1, 0);
                        if (position < 0 || position >= signatures.Length) throw new TrezorException("The Trezor returned a signature that could not be read");
                        signatures[position] = signature;
                    }
                    var piece = progress.Blob(3);
                    if (piece != null) serialized.Write(piece, 0, piece.Length);
                }
                int kind = (int)answer.Varint(1, 0);
                if (kind == 3) break;
                var details = answer.Message(2);
                int index = details == null ? 0 : (int)details.Varint(1, 0);
                var hash = details == null ? null : details.Blob(2);
                var ack = new PbWriter();
                if (hash == null || hash.Length == 0)
                {
                    if (kind == 0)
                    {
                        if (index < 0 || index >= request.Inputs.Count) throw new TrezorException("The Trezor asked for an input that does not exist");
                        var input = request.Inputs[index];
                        var entry = new PbWriter()
                            .Path(1, path)
                            .Blob(2, Hex.Decode(input.TxId))
                            .Varint(3, input.Vout)
                            .Varint(5, request.Sequence)
                            .Varint(6, request.Segwit ? 3UL : 0UL)
                            .Varint(8, (ulong)input.Value);
                        ack.Message(1, new PbWriter().Message(2, entry));
                    }
                    else if (kind == 1)
                    {
                        if (index < 0 || index >= request.Outputs.Count) throw new TrezorException("The Trezor asked for an output that does not exist");
                        var output = request.Outputs[index];
                        var address = request.AddressOf(output.Script);
                        if (address == null) throw new TrezorException("This payment has an output that the Trezor can't show");
                        var entry = new PbWriter().Text(1, address).Varint(3, (ulong)output.Value).Varint(4, 0);
                        ack.Message(1, new PbWriter().Message(5, entry));
                    }
                    else
                    {
                        throw new TrezorException("The Trezor asked for something this version can't give");
                    }
                }
                else
                {
                    var key = Hex.Encode(hash).ToLowerInvariant();
                    byte[] raw;
                    if (!request.Previous.TryGetValue(key, out raw)) throw new TrezorException("A previous transaction needed by the Trezor is missing");
                    LedgerPreviousTx previous;
                    if (!parsed.TryGetValue(key, out previous))
                    {
                        previous = LedgerPreviousTx.Parse(raw);
                        parsed[key] = previous;
                    }
                    if (kind == 2)
                    {
                        var meta = new PbWriter()
                            .Varint(1, ReadUInt(previous.Version))
                            .Varint(4, ReadUInt(previous.LockTime))
                            .Varint(6, (ulong)previous.Prevouts.Count)
                            .Varint(7, (ulong)previous.Amounts.Count);
                        ack.Message(1, meta);
                    }
                    else if (kind == 0)
                    {
                        if (index < 0 || index >= previous.Prevouts.Count) throw new TrezorException("The Trezor asked for an input that does not exist");
                        var outpoint = previous.Prevouts[index];
                        var entry = new PbWriter()
                            .Blob(2, Reversed(Bytes.Slice(outpoint, 0, 32)))
                            .Varint(3, ReadUInt(Bytes.Slice(outpoint, 32, 4)))
                            .Blob(4, previous.Scripts[index])
                            .Varint(5, ReadUInt(previous.Sequences[index]));
                        ack.Message(1, new PbWriter().Message(2, entry));
                    }
                    else if (kind == 1)
                    {
                        if (index < 0 || index >= previous.Amounts.Count) throw new TrezorException("The Trezor asked for an output that does not exist");
                        var entry = new PbWriter().Varint(1, ReadULong(previous.Amounts[index])).Blob(2, previous.OutputScripts[index]);
                        ack.Message(1, new PbWriter().Message(3, entry));
                    }
                    else
                    {
                        throw new TrezorException("The Trezor asked for something this version can't give");
                    }
                }
                reply = await session.CallAsync(22, ack.ToArray(), ct);
            }
            foreach (var signature in signatures)
            {
                if (signature == null) throw new TrezorException("The Trezor did not sign every input");
                result.Signatures.Add(signature);
            }
            result.Serialized = serialized.ToArray();
            return result;
        }
    }
}

namespace Sillet.Hardware
{
    public static class TrezorImport
    {
        public static async Task<List<DeviceAddressResult>> ReadAllAsync(TrezorSession session, CancellationToken ct)
        {
            var found = new List<DeviceAddressResult>();
            TrezorException last = null;
            Func<string, Func<Task<string>>, Task> attempt = async (group, read) =>
            {
                try
                {
                    found.Add(new DeviceAddressResult(group, await read()));
                }
                catch (TrezorException e) when (e.Code != 4)
                {
                    last = e;
                }
            };
            await attempt("evm", () => TrezorEthereum.GetAddressAsync(session, TrezorEthereum.DefaultPath, ct));
            await attempt("solana", () => TrezorSolana.GetAddressAsync(session, TrezorSolana.DefaultPath, ct));
            await attempt("xrp", () => TrezorRipple.GetAddressAsync(session, TrezorRipple.DefaultPath, ct));
            var chains = new UtxoChain[] { new BitcoinChain(), new LitecoinChain(), new DogecoinChain(), new BitcoinCashChain() };
            foreach (var chain in chains)
            {
                var current = chain;
                bool segwit = current is BitcoinChain || current is LitecoinChain;
                await attempt(current.Id, async () =>
                {
                    var key = await TrezorBitcoin.GetPublicKeyAsync(session, current.DerivationPath, TrezorBitcoin.CoinName(current.Id), segwit, ct);
                    return current.AddressFromPublicKey(key);
                });
            }
            if (found.Count == 0) throw last ?? new TrezorException("The Trezor did not return any address");
            return found;
        }
    }
}
