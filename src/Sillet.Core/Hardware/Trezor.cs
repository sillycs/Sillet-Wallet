// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Sillet.Core;
using Sillet.Encoding;
using Sillet.Net;

namespace Sillet.Hardware
{
    public sealed class TrezorException : Exception
    {
        public TrezorException(string message, int code = 0) : base(message)
        {
            Code = code;
        }

        public int Code { get; }
    }

    public sealed class PbWriter
    {
        private readonly MemoryStream stream = new MemoryStream();

        private void WriteVarint(ulong value)
        {
            while (value >= 0x80)
            {
                stream.WriteByte((byte)(value | 0x80));
                value >>= 7;
            }
            stream.WriteByte((byte)value);
        }

        private void WriteTag(int field, int wire)
        {
            WriteVarint((ulong)((field << 3) | wire));
        }

        public PbWriter Varint(int field, ulong value)
        {
            WriteTag(field, 0);
            WriteVarint(value);
            return this;
        }

        public PbWriter Bool(int field, bool value)
        {
            return Varint(field, value ? 1UL : 0UL);
        }

        public PbWriter Blob(int field, byte[] value)
        {
            value = value ?? new byte[0];
            WriteTag(field, 2);
            WriteVarint((ulong)value.Length);
            stream.Write(value, 0, value.Length);
            return this;
        }

        public PbWriter Text(int field, string value)
        {
            return Blob(field, System.Text.Encoding.UTF8.GetBytes(value ?? ""));
        }

        public PbWriter Message(int field, PbWriter inner)
        {
            return Blob(field, inner.ToArray());
        }

        public PbWriter Path(int field, uint[] path)
        {
            foreach (var element in path) Varint(field, element);
            return this;
        }

        public byte[] ToArray()
        {
            return stream.ToArray();
        }
    }

    public sealed class PbReader
    {
        private sealed class Entry
        {
            public int Number;
            public ulong Number64;
            public byte[] Data;
        }

        private readonly List<Entry> entries = new List<Entry>();

        public PbReader(byte[] data)
        {
            int position = 0;
            while (position < data.Length)
            {
                var tag = ReadVarint(data, ref position);
                int number = (int)(tag >> 3);
                int wire = (int)(tag & 7);
                var entry = new Entry { Number = number };
                if (wire == 0)
                {
                    entry.Number64 = ReadVarint(data, ref position);
                }
                else if (wire == 2)
                {
                    int length = (int)ReadVarint(data, ref position);
                    if (length < 0 || position + length > data.Length) throw new TrezorException("The Trezor sent a message that could not be read");
                    entry.Data = Bytes.Slice(data, position, length);
                    position += length;
                }
                else if (wire == 1)
                {
                    if (position + 8 > data.Length) throw new TrezorException("The Trezor sent a message that could not be read");
                    entry.Data = Bytes.Slice(data, position, 8);
                    position += 8;
                }
                else if (wire == 5)
                {
                    if (position + 4 > data.Length) throw new TrezorException("The Trezor sent a message that could not be read");
                    entry.Data = Bytes.Slice(data, position, 4);
                    position += 4;
                }
                else
                {
                    throw new TrezorException("The Trezor sent a message that could not be read");
                }
                entries.Add(entry);
            }
        }

        private static ulong ReadVarint(byte[] data, ref int position)
        {
            ulong result = 0;
            int shift = 0;
            while (true)
            {
                if (position >= data.Length || shift > 63) throw new TrezorException("The Trezor sent a message that could not be read");
                var b = data[position++];
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return result;
                shift += 7;
            }
        }

        public bool Has(int number)
        {
            foreach (var entry in entries) if (entry.Number == number) return true;
            return false;
        }

        public ulong Varint(int number, ulong fallback = 0)
        {
            foreach (var entry in entries) if (entry.Number == number && entry.Data == null) return entry.Number64;
            return fallback;
        }

        public bool Flag(int number)
        {
            return Varint(number, 0) != 0;
        }

        public byte[] Blob(int number)
        {
            foreach (var entry in entries) if (entry.Number == number && entry.Data != null) return entry.Data;
            return null;
        }

        public string Text(int number)
        {
            var data = Blob(number);
            return data == null ? null : System.Text.Encoding.UTF8.GetString(data);
        }

        public PbReader Message(int number)
        {
            var data = Blob(number);
            return data == null ? null : new PbReader(data);
        }
    }

    public sealed class TrezorReply
    {
        public TrezorReply(int type, byte[] payload)
        {
            Type = type;
            Payload = payload;
        }

        public int Type { get; }
        public byte[] Payload { get; }
    }

    public interface ITrezorTransport : IDisposable
    {
        Task<TrezorReply> CallAsync(int type, byte[] payload, CancellationToken ct);
    }

    public sealed class TrezorBridgeTransport : ITrezorTransport
    {
        private const string BaseUrl = "http://127.0.0.1:21325";
        private static readonly HttpClient Client = CreateClient();
        private string session;

        private TrezorBridgeTransport(string session)
        {
            this.session = session;
        }

        private static HttpClient CreateClient()
        {
            var handler = new HttpClientHandler { UseProxy = false };
            return new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        }

        private static async Task<string> PostAsync(string path, string body, TimeSpan limit, CancellationToken ct)
        {
            using (var source = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                source.CancelAfter(limit);
                using (var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + path))
                {
                    request.Headers.TryAddWithoutValidation("Origin", "https://wallet.trezor.io");
                    var content = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes(body ?? ""));
                    content.Headers.TryAddWithoutValidation("Content-Type", "application/octet-stream");
                    request.Content = content;
                    HttpResponseMessage response;
                    try
                    {
                        response = await Client.SendAsync(request, source.Token).ConfigureAwait(false);
                    }
                    catch (HttpRequestException)
                    {
                        throw new TrezorException("Trezor Bridge is not running. Open Trezor Suite (or install Trezor Bridge), connect your Trezor and try again");
                    }
                    catch (OperationCanceledException)
                    {
                        if (ct.IsCancellationRequested) throw;
                        throw new TrezorException("The Trezor did not answer in time");
                    }
                    using (response)
                    {
                        var text = (await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim();
                        if (!response.IsSuccessStatusCode) throw new TrezorException(BridgeError(text));
                        return text;
                    }
                }
            }
        }

        private static string BridgeError(string text)
        {
            string message = text;
            try
            {
                var json = JsonValue.Parse(text);
                JsonValue error;
                if (json.IsObject && json.TryGet("error", out error) && error.IsString) message = error.AsString();
            }
            catch (FormatException)
            {
            }
            var lower = (message ?? "").ToLowerInvariant();
            if (lower.Contains("wrong previous session") || lower.Contains("device disconnected") || lower.Contains("closed device") || lower.Contains("unable to open"))
                return "The Trezor is busy or was unplugged. Close other apps that use it (like Trezor Suite), reconnect it and try again";
            return "Trezor Bridge error: " + message;
        }

        public static async Task<TrezorBridgeTransport> OpenAsync(CancellationToken ct)
        {
            var limit = TimeSpan.FromSeconds(10);
            await PostAsync("/", "", limit, ct).ConfigureAwait(false);
            var listing = JsonValue.Parse(await PostAsync("/enumerate", "", limit, ct).ConfigureAwait(false));
            if (!listing.IsArray) throw new TrezorException("Connect your Trezor with a cable and try again");
            string path = null;
            string previous = null;
            foreach (var item in listing.Items)
            {
                JsonValue debug, pathValue, sessionValue;
                if (item.TryGet("debug", out debug) && debug.IsTrue) continue;
                if (!item.TryGet("path", out pathValue) || !pathValue.IsString) continue;
                path = pathValue.AsString();
                if (item.TryGet("session", out sessionValue) && sessionValue.IsString) previous = sessionValue.AsString();
                break;
            }
            if (path == null) throw new TrezorException("Connect your Trezor with a cable and try again");
            var acquired = JsonValue.Parse(await PostAsync("/acquire/" + path + "/" + (previous ?? "null"), "{}", limit, ct).ConfigureAwait(false));
            JsonValue id;
            if (!acquired.IsObject || !acquired.TryGet("session", out id) || !id.IsString) throw new TrezorException("The Trezor could not be opened");
            return new TrezorBridgeTransport(id.AsString());
        }

        public async Task<TrezorReply> CallAsync(int type, byte[] payload, CancellationToken ct)
        {
            if (session == null) throw new TrezorException("The Trezor is not connected");
            var frame = new byte[6 + payload.Length];
            frame[0] = (byte)(type >> 8);
            frame[1] = (byte)type;
            frame[2] = (byte)(payload.Length >> 24);
            frame[3] = (byte)(payload.Length >> 16);
            frame[4] = (byte)(payload.Length >> 8);
            frame[5] = (byte)payload.Length;
            Buffer.BlockCopy(payload, 0, frame, 6, payload.Length);
            var text = await PostAsync("/call/" + session, Hex.Encode(frame), TimeSpan.FromMinutes(10), ct).ConfigureAwait(false);
            if (text.StartsWith("{"))
            {
                var json = JsonValue.Parse(text);
                JsonValue data;
                if (json.TryGet("data", out data) && data.IsString) text = data.AsString();
            }
            text = text.Trim('"');
            byte[] bytes;
            try
            {
                bytes = Hex.Decode(text);
            }
            catch (FormatException)
            {
                throw new TrezorException("The Trezor sent a message that could not be read");
            }
            if (bytes.Length < 6) throw new TrezorException("The Trezor sent a message that could not be read");
            int replyType = (bytes[0] << 8) | bytes[1];
            long length = ((long)bytes[2] << 24) | ((long)bytes[3] << 16) | ((long)bytes[4] << 8) | bytes[5];
            if (length < 0 || 6 + length > bytes.Length) throw new TrezorException("The Trezor sent a message that could not be read");
            return new TrezorReply(replyType, Bytes.Slice(bytes, 6, (int)length));
        }

        public void Dispose()
        {
            var current = session;
            session = null;
            if (current == null) return;
            try
            {
                PostAsync("/release/" + current, "", TimeSpan.FromSeconds(3), CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (TrezorException)
            {
            }
        }
    }

    public sealed class TrezorSession : IDisposable
    {
        public const int Initialize = 0;
        public const int Success = 2;
        public const int Failure = 3;
        public const int Features = 17;
        public const int PinMatrixRequest = 18;
        public const int Cancel = 20;
        public const int ButtonRequest = 26;
        public const int ButtonAck = 27;
        public const int PassphraseRequest = 41;
        public const int PassphraseAck = 42;

        private readonly ITrezorTransport transport;

        private TrezorSession(ITrezorTransport transport)
        {
            this.transport = transport;
        }

        public string Model { get; private set; }
        public bool Initialized { get; private set; }

        public static async Task<TrezorSession> StartAsync(ITrezorTransport transport, CancellationToken ct)
        {
            var session = new TrezorSession(transport);
            var reply = await session.CallAsync(Initialize, new byte[0], ct).ConfigureAwait(false);
            if (reply.Type != Features) throw new TrezorException("The Trezor answered in an unexpected way");
            var features = new PbReader(reply.Payload);
            session.Model = features.Text(21) ?? features.Text(44) ?? "Trezor";
            session.Initialized = !features.Has(12) || features.Flag(12);
            if (!session.Initialized) throw new TrezorException("This Trezor is not set up yet. Set it up with Trezor Suite first");
            return session;
        }

        public async Task<TrezorReply> CallAsync(int type, byte[] payload, CancellationToken ct)
        {
            var reply = await transport.CallAsync(type, payload, ct).ConfigureAwait(false);
            while (true)
            {
                if (reply.Type == ButtonRequest)
                {
                    reply = await transport.CallAsync(ButtonAck, new byte[0], ct).ConfigureAwait(false);
                    continue;
                }
                if (reply.Type == PassphraseRequest)
                {
                    reply = await transport.CallAsync(PassphraseAck, new PbWriter().Bool(3, true).ToArray(), ct).ConfigureAwait(false);
                    continue;
                }
                if (reply.Type == PinMatrixRequest)
                {
                    try
                    {
                        await transport.CallAsync(Cancel, new byte[0], ct).ConfigureAwait(false);
                    }
                    catch (TrezorException)
                    {
                    }
                    throw new TrezorException("This Trezor asks for its PIN on the computer. Unlock it with Trezor Suite first, or use a model that takes the PIN on its own screen");
                }
                if (reply.Type == Failure) throw FailureFrom(reply.Payload);
                return reply;
            }
        }

        private static TrezorException FailureFrom(byte[] payload)
        {
            var failure = new PbReader(payload);
            int code = (int)failure.Varint(1, 0);
            var message = failure.Text(2);
            switch (code)
            {
                case 4: return new TrezorException("You rejected the transaction on your Trezor", code);
                case 5:
                case 6:
                case 7: return new TrezorException("Unlock your Trezor with its PIN and try again", code);
                case 11: return new TrezorException("This Trezor is not set up yet. Set it up with Trezor Suite first", code);
                case 15:
                case 19: return new TrezorException("The Trezor is busy. Finish what it is showing and try again", code);
                case 10: return new TrezorException("Not enough funds, according to the Trezor", code);
                default: return new TrezorException(string.IsNullOrEmpty(message) ? "The Trezor returned an error (" + code + ")" : "The Trezor said: " + message, code);
            }
        }

        public void Dispose()
        {
            transport.Dispose();
        }
    }

    public static class TrezorPath
    {
        public static uint[] Parse(string path)
        {
            var parts = path.Split('/');
            var result = new List<uint>();
            foreach (var part in parts)
            {
                if (part == "m" || part.Length == 0) continue;
                bool hardened = part.EndsWith("'") || part.EndsWith("h");
                var number = hardened ? part.Substring(0, part.Length - 1) : part;
                uint value;
                if (!uint.TryParse(number, out value)) throw new TrezorException("The derivation path is not valid");
                result.Add(hardened ? value | 0x80000000u : value);
            }
            return result.ToArray();
        }
    }
}
