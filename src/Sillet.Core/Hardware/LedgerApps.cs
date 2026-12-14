// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Sillet.Chains.Sui;
using Sillet.Chains.Ton;
using Sillet.Crypto;
using Sillet.Encoding;

namespace Sillet.Hardware
{
    public sealed class LedgerAppInfo
    {
        public LedgerAppInfo(string name, string version)
        {
            Name = name;
            Version = version;
        }

        public string Name { get; }
        public string Version { get; }

        public bool AtLeast(int major, int minor)
        {
            var parts = (Version ?? "").Split('.');
            int currentMajor, currentMinor;
            if (parts.Length < 2 || !int.TryParse(parts[0], out currentMajor) || !int.TryParse(parts[1], out currentMinor)) return false;
            return currentMajor > major || (currentMajor == major && currentMinor >= minor);
        }
    }

    public static class LedgerDashboard
    {
        public static async Task<LedgerAppInfo> GetAppAsync(ILedgerTransport transport, CancellationToken ct)
        {
            try
            {
                var answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(0xB0, 0x01, 0x00, 0x00, new byte[0]), ct), "Ledger");
                if (answer.Length < 3 || answer[0] != 1) return null;
                int nameLength = answer[1];
                if (answer.Length < 3 + nameLength) return null;
                var name = System.Text.Encoding.ASCII.GetString(answer, 2, nameLength);
                int versionLength = answer[2 + nameLength];
                if (answer.Length < 3 + nameLength + versionLength) return null;
                var version = System.Text.Encoding.ASCII.GetString(answer, 3 + nameLength, versionLength);
                return new LedgerAppInfo(name, version);
            }
            catch (LedgerException)
            {
                return null;
            }
        }
    }

    public static class LedgerKeys
    {
        public static byte[] Compress(byte[] key)
        {
            if (key.Length == 33) return key;
            if (key.Length != 65 || key[0] != 4) throw new LedgerException("The Ledger returned a public key that could not be read");
            var compressed = new byte[33];
            compressed[0] = (byte)((key[64] & 1) == 0 ? 0x02 : 0x03);
            Buffer.BlockCopy(key, 1, compressed, 1, 32);
            return compressed;
        }

        public static void SplitDer(byte[] der, out byte[] r, out byte[] s)
        {
            r = null;
            s = null;
            if (der == null || der.Length < 8 || der[0] != 0x30) throw new LedgerException("The Ledger returned a signature that could not be read");
            int position = 2;
            if (der[1] > 0x80) position = 2 + (der[1] & 0x7F);
            if (position + 2 > der.Length || der[position] != 0x02) throw new LedgerException("The Ledger returned a signature that could not be read");
            int rLength = der[position + 1];
            int rStart = position + 2;
            int sMarker = rStart + rLength;
            if (sMarker + 2 > der.Length || der[sMarker] != 0x02) throw new LedgerException("The Ledger returned a signature that could not be read");
            int sLength = der[sMarker + 1];
            int sStart = sMarker + 2;
            if (sStart + sLength > der.Length) throw new LedgerException("The Ledger returned a signature that could not be read");
            r = Fit(der, rStart, rLength);
            s = Fit(der, sStart, sLength);
        }

        private static byte[] Fit(byte[] data, int start, int length)
        {
            while (length > 32 && data[start] == 0)
            {
                start++;
                length--;
            }
            if (length > 32) throw new LedgerException("The Ledger returned a signature that could not be read");
            var output = new byte[32];
            Buffer.BlockCopy(data, start, output, 32 - length, length);
            return output;
        }
    }

    public static class LedgerXrp
    {
        public const string DefaultPath = "m/44'/144'/0'/0/0";
        private const byte Cla = 0xE0;
        private const byte Curve = 0x40;

        public static async Task<LedgerAddress> GetAddressAsync(ILedgerTransport transport, string path, CancellationToken ct)
        {
            var answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x02, 0x00, Curve, LedgerEthereum.PathBytes(path)), ct), "XRP");
            if (answer.Length < 2) throw new LedgerException("The Ledger returned an address that could not be read");
            int keyLength = answer[0];
            if (answer.Length < 2 + keyLength) throw new LedgerException("The Ledger returned an address that could not be read");
            var key = new byte[keyLength];
            Buffer.BlockCopy(answer, 1, key, 0, keyLength);
            int addressLength = answer[1 + keyLength];
            if (answer.Length < 2 + keyLength + addressLength) throw new LedgerException("The Ledger returned an address that could not be read");
            var address = System.Text.Encoding.ASCII.GetString(answer, 2 + keyLength, addressLength);
            return new LedgerAddress(address, LedgerKeys.Compress(key));
        }

        public static async Task<byte[]> SignAsync(ILedgerTransport transport, string path, byte[] blob, CancellationToken ct)
        {
            var pathBytes = LedgerEthereum.PathBytes(path);
            int offset = 0;
            bool first = true;
            byte[] answer = null;
            while (offset < blob.Length)
            {
                var room = first ? 150 - pathBytes.Length : 150;
                var take = Math.Min(room, blob.Length - offset);
                var more = offset + take < blob.Length;
                var piece = Bytes.Slice(blob, offset, take);
                var data = first ? Bytes.Concat(pathBytes, piece) : piece;
                var p1 = (byte)((first ? 0x00 : 0x01) | (more ? 0x80 : 0x00));
                answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x04, p1, Curve, data), ct), "XRP");
                offset += take;
                first = false;
            }
            if (answer == null || answer.Length < 8) throw new LedgerException("The Ledger returned a signature that could not be read");
            return answer;
        }
    }

    public static class LedgerCosmos
    {
        public const string DefaultPath = "m/44'/118'/0'/0/0";
        private const byte Cla = 0x55;
        private const int ChunkSize = 250;

        private static byte[] PathLittleEndian(string path)
        {
            var numbers = new List<uint>();
            foreach (var raw in path.Split('/'))
            {
                if (raw == "m" || raw.Length == 0) continue;
                var hardened = raw.EndsWith("'", StringComparison.Ordinal);
                var number = uint.Parse(hardened ? raw.Substring(0, raw.Length - 1) : raw);
                numbers.Add(hardened ? number | 0x80000000u : number);
            }
            if (numbers.Count != 5) throw new LedgerException("This Cosmos path is not supported by the Ledger");
            var bytes = new byte[20];
            for (int i = 0; i < 5; i++)
            {
                bytes[i * 4] = (byte)numbers[i];
                bytes[i * 4 + 1] = (byte)(numbers[i] >> 8);
                bytes[i * 4 + 2] = (byte)(numbers[i] >> 16);
                bytes[i * 4 + 3] = (byte)(numbers[i] >> 24);
            }
            return bytes;
        }

        public static async Task<LedgerAddress> GetAddressAsync(ILedgerTransport transport, string path, string hrp, CancellationToken ct)
        {
            var hrpBytes = System.Text.Encoding.ASCII.GetBytes(hrp);
            var data = Bytes.Concat(new[] { (byte)hrpBytes.Length }, hrpBytes, PathLittleEndian(path));
            var answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x04, 0x00, 0x00, data), ct), "Cosmos");
            if (answer.Length < 34) throw new LedgerException("The Ledger returned an address that could not be read");
            var key = Bytes.Take(answer, 33);
            var address = System.Text.Encoding.ASCII.GetString(answer, 33, answer.Length - 33);
            return new LedgerAddress(address, key);
        }

        public static async Task<byte[]> SignAsync(ILedgerTransport transport, string path, byte[] message, CancellationToken ct)
        {
            var chunks = new List<byte[]> { PathLittleEndian(path) };
            for (int offset = 0; offset < message.Length; offset += ChunkSize)
                chunks.Add(Bytes.Slice(message, offset, Math.Min(ChunkSize, message.Length - offset)));
            byte[] answer = null;
            for (int i = 0; i < chunks.Count; i++)
            {
                byte p1 = i == 0 ? (byte)0x00 : (i + 1 == chunks.Count ? (byte)0x02 : (byte)0x01);
                answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x02, p1, 0x00, chunks[i]), ct), "Cosmos");
            }
            if (answer == null || answer.Length < 8) throw new LedgerException("The Ledger returned a signature that could not be read");
            return answer;
        }
    }

    public static class LedgerTon
    {
        public const string DefaultPath = "m/44'/607'/0'/0'/0'/0'";
        private const byte Cla = 0xE0;

        public static async Task<LedgerAddress> GetAddressAsync(ILedgerTransport transport, string path, CancellationToken ct)
        {
            var answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x05, 0x00, 0x00, LedgerEthereum.PathBytes(path)), ct), "TON");
            if (answer.Length != 32) throw new LedgerException("The Ledger returned an address that could not be read");
            return new LedgerAddress(TonChain.Friendly(TonChain.AddressHash(answer), false), answer);
        }

        private static byte[] U32(uint value)
        {
            return Bytes.UInt32BE(value);
        }

        private static byte[] VarUInt(BigInteger value)
        {
            if (value.IsZero) return new byte[] { 0 };
            var bytes = BigInts.ToUnsignedBigEndian(value);
            return Bytes.Concat(new[] { (byte)bytes.Length }, bytes);
        }

        public static async Task<byte[]> SignTransferAsync(ILedgerTransport transport, string path, uint seqno, uint timeout, BigInteger amount, byte[] destination, bool bounce, int sendMode, string memo, byte[] expectedHash, byte[] publicKey, CancellationToken ct)
        {
            var package = new List<byte>();
            package.Add(0);
            package.AddRange(U32(seqno));
            package.AddRange(U32(timeout));
            package.AddRange(VarUInt(amount));
            package.Add(0);
            package.AddRange(destination);
            package.Add((byte)(bounce ? 1 : 0));
            package.Add((byte)sendMode);
            package.Add(0);
            if (string.IsNullOrEmpty(memo))
            {
                package.Add(0);
                package.Add(0);
            }
            else
            {
                var text = System.Text.Encoding.UTF8.GetBytes(memo);
                if (text.Length > 120) throw new LedgerException("The memo is too long to sign on the Ledger");
                var cell = new TonBuilder().UInt(0, 32).Bytes(text).Build();
                package.Add(1);
                package.Add((byte)(cell.Depth >> 8));
                package.Add((byte)cell.Depth);
                package.AddRange(cell.Hash());
                package.Add(1);
                package.AddRange(U32(0));
                package.Add((byte)(text.Length >> 8));
                package.Add((byte)text.Length);
                package.AddRange(text);
            }
            var bytes = package.ToArray();
            LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x06, 0x00, 0x03, LedgerEthereum.PathBytes(path)), ct), "TON");
            byte[] answer = null;
            for (int offset = 0; offset < bytes.Length; offset += 255)
            {
                var take = Math.Min(255, bytes.Length - offset);
                var last = offset + take >= bytes.Length;
                answer = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(Cla, 0x06, 0x00, last ? (byte)0x00 : (byte)0x02, Bytes.Slice(bytes, offset, take)), ct), "TON");
            }
            if (answer == null || answer.Length < 98) throw new LedgerException("The Ledger returned a signature that could not be read");
            var signature = Bytes.Slice(answer, 1, 64);
            var hash = Bytes.Slice(answer, 66, 32);
            if (!Bytes.Equal(hash, expectedHash)) throw new LedgerException("The Ledger signed something different from what Sillet showed. Nothing was sent");
            if (!Ed25519Keys.Verify(publicKey, hash, signature)) throw new LedgerException("The Ledger returned a signature that is not valid");
            return signature;
        }
    }

    public static class LedgerSui
    {
        public const string DefaultPath = "m/44'/784'/0'/0'/0'";
        private const int BlockSize = 180;

        private static byte[] PathLittleEndian(string path)
        {
            var numbers = new List<uint>();
            foreach (var raw in path.Split('/'))
            {
                if (raw == "m" || raw.Length == 0) continue;
                var hardened = raw.EndsWith("'", StringComparison.Ordinal);
                var number = uint.Parse(hardened ? raw.Substring(0, raw.Length - 1) : raw);
                numbers.Add(hardened ? number | 0x80000000u : number);
            }
            var bytes = new byte[1 + numbers.Count * 4];
            bytes[0] = (byte)numbers.Count;
            for (int i = 0; i < numbers.Count; i++)
            {
                bytes[1 + i * 4] = (byte)numbers[i];
                bytes[2 + i * 4] = (byte)(numbers[i] >> 8);
                bytes[3 + i * 4] = (byte)(numbers[i] >> 16);
                bytes[4 + i * 4] = (byte)(numbers[i] >> 24);
            }
            return bytes;
        }

        private static async Task<byte[]> ExchangeBlocksAsync(ILedgerTransport transport, byte ins, IList<byte[]> payloads, CancellationToken ct)
        {
            var blocks = new Dictionary<string, byte[]>();
            var start = new List<byte> { 0x00 };
            foreach (var payload in payloads)
            {
                var pieces = new List<byte[]>();
                for (int offset = 0; offset < payload.Length; offset += BlockSize)
                    pieces.Add(Bytes.Slice(payload, offset, Math.Min(BlockSize, payload.Length - offset)));
                var link = new byte[32];
                for (int i = pieces.Count - 1; i >= 0; i--)
                {
                    var linked = Bytes.Concat(link, pieces[i]);
                    link = Hashes.Sha256(linked);
                    blocks[Hex.Encode(link)] = linked;
                }
                start.AddRange(link);
            }
            var next = start.ToArray();
            var result = new List<byte>();
            while (true)
            {
                var reply = LedgerProtocol.CheckStatus(await transport.ExchangeAsync(LedgerProtocol.Apdu(0x00, ins, 0x00, 0x00, next), ct), "Sui");
                if (reply.Length < 1) throw new LedgerException("The Ledger sent an unexpected answer");
                var kind = reply[0];
                var body = Bytes.Skip(reply, 1);
                if (kind == 0 || kind == 1)
                {
                    result.AddRange(body);
                    if (kind == 1) return result.ToArray();
                    next = new byte[] { 4 };
                }
                else if (kind == 2)
                {
                    byte[] chunk;
                    next = blocks.TryGetValue(Hex.Encode(body), out chunk) ? Bytes.Concat(new byte[] { 1 }, chunk) : new byte[] { 2 };
                }
                else if (kind == 3)
                {
                    blocks[Hex.Encode(Hashes.Sha256(body))] = body;
                    next = new byte[] { 3 };
                }
                else throw new LedgerException("The Ledger sent an unexpected answer");
            }
        }

        public static async Task<LedgerAddress> GetAddressAsync(ILedgerTransport transport, string path, CancellationToken ct)
        {
            var result = await ExchangeBlocksAsync(transport, 0x02, new List<byte[]> { PathLittleEndian(path) }, ct);
            if (result.Length < 2) throw new LedgerException("The Ledger returned an address that could not be read");
            int keyLength = result[0];
            if (keyLength != 32 || result.Length < 1 + keyLength) throw new LedgerException("The Ledger returned an address that could not be read");
            var key = Bytes.Slice(result, 1, keyLength);
            return new LedgerAddress(SuiChain.AddressFromPublicKey(key), key);
        }

        public static async Task<byte[]> SignAsync(ILedgerTransport transport, string path, byte[] transaction, CancellationToken ct)
        {
            var intentMessage = Bytes.Concat(new byte[] { 0, 0, 0 }, transaction);
            var payload = Bytes.Concat(Bytes.UInt32LE((uint)intentMessage.Length), intentMessage);
            var result = await ExchangeBlocksAsync(transport, 0x03, new List<byte[]> { payload, PathLittleEndian(path) }, ct);
            if (result.Length < 64) throw new LedgerException("The Ledger returned a signature that could not be read");
            return Bytes.Take(result, 64);
        }
    }
}
