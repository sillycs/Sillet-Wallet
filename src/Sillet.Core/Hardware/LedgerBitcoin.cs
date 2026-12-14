// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Sillet.Crypto;
using Sillet.Encoding;

namespace Sillet.Hardware
{
    public sealed class LedgerPreviousTx
    {
        public byte[] Version;
        public List<byte[]> Prevouts = new List<byte[]>();
        public List<byte[]> Scripts = new List<byte[]>();
        public List<byte[]> Sequences = new List<byte[]>();
        public List<byte[]> Amounts = new List<byte[]>();
        public List<byte[]> OutputScripts = new List<byte[]>();
        public byte[] LockTime;

        public static LedgerPreviousTx Parse(byte[] raw)
        {
            var tx = new LedgerPreviousTx();
            int position = 0;
            tx.Version = Take(raw, ref position, 4);
            bool witness = raw.Length > 6 && raw[4] == 0x00 && raw[5] != 0x00;
            if (witness) position += 2;
            var inputCount = (int)ReadVarInt(raw, ref position);
            for (int i = 0; i < inputCount; i++)
            {
                tx.Prevouts.Add(Take(raw, ref position, 36));
                var scriptLength = (int)ReadVarInt(raw, ref position);
                tx.Scripts.Add(Take(raw, ref position, scriptLength));
                tx.Sequences.Add(Take(raw, ref position, 4));
            }
            var outputCount = (int)ReadVarInt(raw, ref position);
            for (int i = 0; i < outputCount; i++)
            {
                tx.Amounts.Add(Take(raw, ref position, 8));
                var scriptLength = (int)ReadVarInt(raw, ref position);
                tx.OutputScripts.Add(Take(raw, ref position, scriptLength));
            }
            if (witness)
            {
                for (int i = 0; i < inputCount; i++)
                {
                    var items = (int)ReadVarInt(raw, ref position);
                    for (int j = 0; j < items; j++)
                    {
                        var length = (int)ReadVarInt(raw, ref position);
                        Take(raw, ref position, length);
                    }
                }
            }
            tx.LockTime = Take(raw, ref position, 4);
            return tx;
        }

        private static byte[] Take(byte[] raw, ref int position, int count)
        {
            if (count < 0 || position + count > raw.Length) throw new LedgerException("A previous transaction could not be read");
            var piece = Bytes.Slice(raw, position, count);
            position += count;
            return piece;
        }

        private static ulong ReadVarInt(byte[] raw, ref int position)
        {
            if (position >= raw.Length) throw new LedgerException("A previous transaction could not be read");
            var first = raw[position++];
            if (first < 0xfd) return first;
            int size = first == 0xfd ? 2 : first == 0xfe ? 4 : 8;
            var bytes = Take(raw, ref position, size);
            ulong value = 0;
            for (int i = size - 1; i >= 0; i--) value = (value << 8) | bytes[i];
            return value;
        }
    }

    public sealed class LedgerBitcoinRequest
    {
        public string Path;
        public byte[] PublicKey;
        public byte[] ScriptCode;
        public byte[] Version;
        public byte[] Sequence;
        public uint LockTime;
        public byte[] OutputsBlock;
        public List<byte[]> Outpoints = new List<byte[]>();
        public List<uint> Vouts = new List<uint>();
        public List<byte[]> Amounts = new List<byte[]>();
        public List<byte[]> PreviousRaw = new List<byte[]>();
        public bool Bip143;
        public bool TrustedForSegwit;
        public byte SigHash = 0x01;
        public int NewTransactionFlag = 0x02;
    }

    public static class LedgerBitcoin
    {
        private const byte Cla = 0xE0;
        private const int ScriptBlock = 50;

        private static byte[] Var(int value)
        {
            if (value < 0xfd) return new[] { (byte)value };
            return new[] { (byte)0xfd, (byte)value, (byte)(value >> 8) };
        }

        public static async Task<byte[]> GetPublicKeyAsync(ILedgerTransport transport, string path, string app, CancellationToken ct)
        {
            var answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x40, 0x00, 0x00, LedgerEthereum.PathBytes(path)), ct), app);
            if (answer.Length < 2) throw new LedgerException("The Ledger returned an address that could not be read");
            int keyLength = answer[0];
            if (answer.Length < 1 + keyLength) throw new LedgerException("The Ledger returned an address that could not be read");
            return LedgerKeys.Compress(Bytes.Slice(answer, 1, keyLength));
        }

        private static async Task<byte[]> TrustedInputAsync(ILedgerTransport transport, uint vout, LedgerPreviousTx tx, string app, CancellationToken ct)
        {
            Func<bool, byte[], Task<byte[]>> send = async (first, data) =>
                LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x42, first ? (byte)0x00 : (byte)0x80, 0x00, data), ct), app);
            Func<byte[], byte[], Task<byte[]>> sendScript = async (script, tail) =>
            {
                var blocks = new List<byte[]>();
                int offset = 0;
                while (offset != script.Length)
                {
                    var size = Math.Min(ScriptBlock, script.Length - offset);
                    var piece = Bytes.Slice(script, offset, size);
                    blocks.Add(offset + size != script.Length ? piece : Bytes.Concat(piece, tail));
                    offset += size;
                }
                if (script.Length == 0) blocks.Add(tail);
                byte[] last = null;
                foreach (var block in blocks) last = await send(false, block);
                return last;
            };

            await send(true, Bytes.Concat(Bytes.UInt32BE(vout), tx.Version, Var(tx.Prevouts.Count)));
            for (int i = 0; i < tx.Prevouts.Count; i++)
            {
                await send(false, Bytes.Concat(tx.Prevouts[i], Var(tx.Scripts[i].Length)));
                await sendScript(tx.Scripts[i], tx.Sequences[i]);
            }
            await send(false, Var(tx.Amounts.Count));
            for (int i = 0; i < tx.Amounts.Count; i++)
                await send(false, Bytes.Concat(tx.Amounts[i], Var(tx.OutputScripts[i].Length), tx.OutputScripts[i]));
            var result = await sendScript(tx.LockTime, new byte[0]);
            if (result == null || result.Length < 8) throw new LedgerException("The Ledger returned a trusted input that could not be read");
            return result;
        }

        private sealed class HashInput
        {
            public byte[] Value;
            public bool Trusted;
            public byte[] Script;
            public byte[] Sequence;
        }

        private static async Task HashRawAsync(ILedgerTransport transport, bool newTransaction, bool firstRound, byte[] data, bool bip143, int newFlag, string app, CancellationToken ct)
        {
            var p2 = bip143 ? newFlag : 0x00;
            LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x44, firstRound ? (byte)0x00 : (byte)0x80, newTransaction ? (byte)p2 : (byte)0x80, data), ct), app);
        }

        private static async Task StartHashAsync(ILedgerTransport transport, bool newTransaction, byte[] version, IList<HashInput> inputs, bool bip143, int newFlag, string app, CancellationToken ct)
        {
            await HashRawAsync(transport, newTransaction, true, Bytes.Concat(version, Var(inputs.Count)), bip143, newFlag, app, ct);
            foreach (var input in inputs)
            {
                byte[] prefix;
                if (bip143) prefix = input.Trusted ? new byte[] { 0x01, (byte)input.Value.Length } : new byte[] { 0x02 };
                else prefix = input.Trusted ? new byte[] { 0x01, (byte)input.Value.Length } : new byte[] { 0x00 };
                await HashRawAsync(transport, newTransaction, false, Bytes.Concat(prefix, input.Value, Var(input.Script.Length)), bip143, newFlag, app, ct);
                var blocks = new List<byte[]>();
                if (input.Script.Length == 0) blocks.Add(input.Sequence);
                else
                {
                    int offset = 0;
                    while (offset != input.Script.Length)
                    {
                        var size = Math.Min(ScriptBlock, input.Script.Length - offset);
                        var piece = Bytes.Slice(input.Script, offset, size);
                        blocks.Add(offset + size != input.Script.Length ? piece : Bytes.Concat(piece, input.Sequence));
                        offset += size;
                    }
                }
                foreach (var block in blocks) await HashRawAsync(transport, newTransaction, false, block, bip143, newFlag, app, ct);
            }
        }

        private static async Task HashOutputsAsync(ILedgerTransport transport, byte[] outputs, string app, CancellationToken ct)
        {
            int offset = 0;
            while (offset < outputs.Length)
            {
                var size = offset + ScriptBlock >= outputs.Length ? outputs.Length - offset : ScriptBlock;
                var last = offset + size == outputs.Length;
                LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x4A, last ? (byte)0x80 : (byte)0x00, 0x00, Bytes.Slice(outputs, offset, size)), ct), app);
                offset += size;
            }
        }

        private static async Task<byte[]> SignInputAsync(ILedgerTransport transport, string path, uint lockTime, byte sigHash, string app, CancellationToken ct)
        {
            var data = Bytes.Concat(LedgerEthereum.PathBytes(path), new byte[] { 0x00 }, Bytes.UInt32BE(lockTime), new[] { sigHash });
            var answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x48, 0x00, 0x00, data), ct), app);
            if (answer.Length < 9) throw new LedgerException("The Ledger returned a signature that could not be read");
            answer[0] = 0x30;
            return answer;
        }

        public static async Task<List<byte[]>> SignAsync(ILedgerTransport transport, LedgerBitcoinRequest request, string app, CancellationToken ct)
        {
            var values = new List<byte[]>();
            bool trusted = !request.Bip143 || request.TrustedForSegwit;
            for (int i = 0; i < request.Outpoints.Count; i++)
            {
                if (trusted)
                {
                    var previous = LedgerPreviousTx.Parse(request.PreviousRaw[i]);
                    if (request.Vouts[i] >= previous.Amounts.Count || !Bytes.Equal(previous.Amounts[(int)request.Vouts[i]], request.Amounts[i]))
                        throw new LedgerException("A previous transaction does not match the funds being spent");
                    values.Add(await TrustedInputAsync(transport, request.Vouts[i], previous, app, ct));
                }
                else values.Add(Bytes.Concat(request.Outpoints[i], request.Amounts[i]));
            }

            var signatures = new List<byte[]>();
            if (request.Bip143)
            {
                var first = new List<HashInput>();
                for (int i = 0; i < values.Count; i++)
                    first.Add(new HashInput { Value = values[i], Trusted = request.TrustedForSegwit, Script = new byte[0], Sequence = request.Sequence });
                await StartHashAsync(transport, true, request.Version, first, true, request.NewTransactionFlag, app, ct);
                await HashOutputsAsync(transport, request.OutputsBlock, app, ct);
                for (int i = 0; i < values.Count; i++)
                {
                    var single = new List<HashInput> { new HashInput { Value = values[i], Trusted = request.TrustedForSegwit, Script = request.ScriptCode, Sequence = request.Sequence } };
                    await StartHashAsync(transport, false, request.Version, single, true, request.NewTransactionFlag, app, ct);
                    signatures.Add(await SignInputAsync(transport, request.Path, request.LockTime, request.SigHash, app, ct));
                }
            }
            else
            {
                bool firstRun = true;
                for (int i = 0; i < values.Count; i++)
                {
                    var all = new List<HashInput>();
                    for (int k = 0; k < values.Count; k++)
                        all.Add(new HashInput { Value = values[k], Trusted = true, Script = k == i ? request.ScriptCode : new byte[0], Sequence = request.Sequence });
                    await StartHashAsync(transport, firstRun, request.Version, all, false, request.NewTransactionFlag, app, ct);
                    await HashOutputsAsync(transport, request.OutputsBlock, app, ct);
                    signatures.Add(await SignInputAsync(transport, request.Path, request.LockTime, request.SigHash, app, ct));
                    firstRun = false;
                }
            }
            return signatures;
        }
    }
}
