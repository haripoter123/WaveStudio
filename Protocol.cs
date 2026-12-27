using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WaveStudio
{
    // JBL Wave Buds, first generation only. The BLE address is random.
    // Identification uses the classic address returned in the device-info frame.
    internal sealed class Identity
    {
        internal ulong Address;
        internal string Firmware;
        internal string Side;

        internal static Identity Decode(byte[] data)
        {
            if (data == null || data.Length < 29) return null;
            int off = 16;
            if (data[off] != 0x90 || data[off + 1] != 0x20) return null;
            string name = Encoding.ASCII.GetString(data, 0, off).TrimEnd('\0', ' ');
            if (!(name.Equals("JBL WAVE BUDS-L", StringComparison.OrdinalIgnoreCase)
                || name.Equals("JBL WAVE BUDS-R", StringComparison.OrdinalIgnoreCase)
                || name.Equals("JBL WAVE BUDS", StringComparison.OrdinalIgnoreCase))) return null;
            ulong address = 0;
            for (int i = 5; i >= 0; i--) address = (address << 8) | data[off + 4 + i];
            if (address == 0 || address == 0xFFFFFFFFFFFF) return null;
            return new Identity {
                Address = address, Firmware = String.Join(".", data[26], data[27], data[28]),
                Side = name.EndsWith("-L") ? "L" : name.EndsWith("-R") ? "R" : ""
            };
        }
    }

    // Commands normally use a one-byte payload length. Full EQ frames use two.
    internal sealed class Frame
    {
        internal readonly byte Cmd;
        internal readonly byte[] Data;
        internal Frame(byte command, byte[] data) { Cmd = command; Data = data; }

        internal static Frame Read(byte[] packet)
        {
            if (packet == null || packet.Length < 3 || packet[0] != 0xAA) return null;
            bool wide = packet[1] == 0xA2 && packet[2] == 116;
            int start = wide ? 4 : 3;
            if (packet.Length != start + packet[2] || (wide && packet[3] != 0)) return null;
            var data = new byte[packet[2]];
            Buffer.BlockCopy(packet, start, data, 0, data.Length);
            return new Frame(packet[1], data);
        }

        internal static byte[] Make(byte cmd, params byte[] payload)
        {
            if (payload == null || payload.Length > 255) throw new ArgumentException("Длина команды");
            int start = cmd == 0xA2 && payload.Length == 116 ? 4 : 3;
            byte[] buf = new byte[payload.Length + start];
            buf[0] = 0xAA; buf[1] = cmd; buf[2] = (byte)payload.Length;
            Buffer.BlockCopy(payload, 0, buf, start, payload.Length);
            return buf;
        }
    }

    internal enum Feature
    {
        Info, Battery, Ambient, Smart, Voice, Gestures, Prompts, Limit,
        AutoOff, Find, Eq, Factory, Serial, Power
    }

    internal static class Protocol
    {
        internal static readonly Guid Service = new Guid("65786365-6c70-6f69-6e74-2e636f6d0000");
        internal static readonly Guid Notify  = new Guid("65786365-6c70-6f69-6e74-2e636f6d0001");
        internal static readonly Guid Write   = new Guid("65786365-6c70-6f69-6e74-2e636f6d0002");

        internal static bool IsOurAdvertisement(byte[] section)
        {
            return section != null && section.Length >= 4 && section[0] == 0xDF && section[1] == 0xFD
                && section[2] == 0x90 && section[3] == 0x20;
        }

        internal static readonly Feature[] StartingQueries = {
            Feature.Battery, Feature.Ambient, Feature.Smart, Feature.Voice, Feature.Eq,
            Feature.Gestures, Feature.Prompts, Feature.Limit, Feature.AutoOff, Feature.Find, Feature.Factory
        };

        internal static byte[] Query(Feature what)
        {
            switch (what)
            {
                case Feature.Info: return Frame.Make(0x11);
                case Feature.Battery: return Frame.Make(0x25, 0);
                case Feature.Ambient: return Frame.Make(0x91, 0x11);
                case Feature.Smart: return Frame.Make(0x82);
                case Feature.Voice: return Frame.Make(0x98, 1);
                case Feature.Gestures: return Frame.Make(0x77, 1, 0xFF);
                case Feature.Prompts: return Frame.Make(0x93, 4);
                case Feature.Limit: return Frame.Make(0xA5, 1);
                case Feature.AutoOff: return Frame.Make(0x21, 0x30);
                case Feature.Find: return Frame.Make(0x23, 1);
                case Feature.Eq: return Frame.Make(0xA2, 1, 0xFF);
                case Feature.Factory: return Frame.Make(0xA2, 1, 0xCA);
                case Feature.Serial: return Frame.Make(0x94, 1);
                default: throw new ArgumentException("Параметр недоступен для чтения");
            }
        }

        internal static Feature? Kind(Frame f)
        {
            if (f == null) return null;
            var p = f.Data;
            int n = p.Length;
            switch (f.Cmd)
            {
                case 0x12: if (Identity.Decode(p) != null) return Feature.Info; break;
                case 0x25: if (n >= 5 && p[0] == 1) return Feature.Battery; break;
                case 0x91: if (n >= 7 && p[0] == 0x12 && p[1] == 1 && p[3] == 2 && p[5] == 3 &&
                        p[4] <= 1 && p[6] <= 1) return Feature.Ambient; break;
                case 0x83: if (n == 8) return Feature.Smart; break;
                case 0x98: if (n >= 3 && p[0] == 2 && p[1] <= 3 && p[2] <= 1) return Feature.Voice; break;
                case 0x77: if ((n == 17 || n == 9) && p[0] == 2) return Feature.Gestures; break;
                case 0x93: if (n >= 2 && p[0] == 5 && p[1] <= 1) return Feature.Prompts; break;
                case 0xA5: if (n >= 3 && p[0] == 2 && p[2] <= 1) return Feature.Limit; break;
                case 0x22: if (n >= 13 && p[0] == 0x30 && p[10] <= 1) return Feature.AutoOff; break;
                case 0x23: if (n >= 3 && p[0] == 2) return Feature.Find; break;
                case 0xA2:
                    if (n == 116 && p[0] == 2 && p[15] == 10) return Feature.Eq;
                    if (n == 116 && p[0] == 4 && p[1] == 0xCA) return Feature.Factory;
                    break;
                case 0x94: if (n >= 2 && n <= 33 && p[0] == 2) return Feature.Serial; break;
            }
            return null;
        }

        static readonly byte[][] SmartModes = {
            new byte[]{ 197,0,46,0,24,1,255,255 },
            new byte[]{ 0,1,46,0,24,1,255,255 },
            new byte[]{ 197,0,46,0,120,0,255,255 }
        };

        internal static int GetSmart(byte[] p) { return Array.FindIndex(SmartModes, a => a.SequenceEqual(p)); }
        internal static byte[] Smart(int mode)
        {
            if (mode < 0 || mode > 2) throw new ArgumentOutOfRangeException("mode");
            return Frame.Make(0x81, SmartModes[mode]);
        }
        internal static byte[] Ambient(int mode)
        {
            switch (mode)
            {
                case 0: return Frame.Make(0x91, 0x13);
                case 1: return Frame.Make(0x91, 0x10, 1, 0, 2, 1, 3, 0);
                case 2: return Frame.Make(0x91, 0x10, 1, 0, 2, 0, 3, 1);
                default: throw new ArgumentOutOfRangeException("mode");
            }
        }

        internal static byte Flag(bool value) { return (byte)(value ? 1 : 0); }

        internal static byte[] Voice(bool on, int level)
        {
            if (level < 1 || level > 3) throw new ArgumentOutOfRangeException("level");
            return Frame.Make(0x98, 0, (byte)level, Flag(on));
        }
        internal static byte[] Prompts(bool on) { return Frame.Make(0x93, 3, Flag(on)); }
        internal static byte[] Limiter(bool on) { return Frame.Make(0xA5, 0, 1, Flag(on)); }
        internal static byte[] Find(bool left, bool right) { return Frame.Make(0x23, 0, Flag(left), Flag(right)); }
        internal static byte[] PowerOff() { return Frame.Make(0x97); }
        internal static byte[] AutoOff(bool on, int minutes)
        {
            if (minutes < 1 || minutes > 240) throw new ArgumentOutOfRangeException("minutes");
            return Frame.Make(0x33, Flag(on), (byte)minutes, (byte)(minutes >> 8));
        }

        // Event indices are tap, double tap, triple tap, hold.
        internal static readonly byte[][] EventCodes = {
            new byte[]{6,7,8,0x0C}, new byte[]{9,0x0A,0x0B,0x0E}
        };
        internal static readonly byte[][] GesturePresets = {
            new byte[]{8,5,6,0xA1}, new byte[]{0x0D,4,0,0xA1},
            new byte[]{1,2,0,0xA1}, new byte[]{0,0,0,0}
        };
        internal static readonly byte[] Actions = {0x08, 0x05, 0x06, 0x01, 0x02, 0x0D, 0x04, 0xA1, 0};
        internal static byte[] Gesture(int side, byte[] actions)
        {
            if (side < 0 || side > 1 || actions == null || actions.Length != 4 ||
                actions.Any(a => !Actions.Contains(a))) throw new ArgumentException("Недопустимое назначение");
            byte[] payload = new byte[9];
            int index = 1;
            foreach (int i in new[] {0,3,1,2})
            {
                payload[index++] = EventCodes[side][i];
                payload[index++] = actions[i];
            }
            return Frame.Make(0x77, payload);
        }
    }

    internal sealed class Headset
    {
        internal Identity Id;
        internal int? Left, Right;
        internal bool ChargingLeft, ChargingRight;
        internal int? Ambient, Smart, VoiceLevel, Minutes;
        internal bool? VoiceOn, Prompts, Limit, AutoOff, FindLeft, FindRight;
        internal bool HasBattery, HasFind;
        internal string Serial;
        internal byte[][] Gestures = { null, null };
        internal EqCurve Eq;
        internal FilterBand[] Factory;

        internal Headset Snapshot()
        {
            var copy = (Headset)MemberwiseClone();
            copy.Gestures = (byte[][])Gestures.Clone(); // individual arrays are replaced on change
            return copy;
        }

        internal static int? Percent(byte b) { return (b & 127) > 100 ? (int?)null : (b & 127); }

        internal bool Apply(Frame f)
        {
            var kind = Protocol.Kind(f);
            if (!kind.HasValue) return false;
            var p = f.Data;
            switch (kind.Value)
            {
                case Feature.Info: Id = Identity.Decode(p); break;
                case Feature.Battery:
                    HasBattery = true;
                    Left = Percent(p[3]); Right = Percent(p[4]);
                    ChargingLeft = Left.HasValue && p[3] >= 128;
                    ChargingRight = Right.HasValue && p[4] >= 128;
                    break;
                case Feature.Ambient: Ambient = p[6] == 1 ? 2 : p[4] == 1 ? 1 : 0; break;
                case Feature.Smart: Smart = Protocol.GetSmart(p); break;
                case Feature.Voice: VoiceOn = p[2] == 1; VoiceLevel = p[1] == 0 ? 2 : (int)p[1]; break;
                case Feature.Prompts: Prompts = p[1] == 1; break;
                case Feature.Limit: Limit = p[2] == 1; break;
                case Feature.AutoOff:
                    AutoOff = p[10] == 1;
                    Minutes = p[11] + 256 * p[12];
                    break;
                case Feature.Find:
                    HasFind = true;
                    FindLeft = p[1] <= 1 ? (bool?)(p[1] == 1) : null;
                    FindRight = p[2] <= 1 ? (bool?)(p[2] == 1) : null;
                    break;
                case Feature.Gestures:
                    var pairs = new Dictionary<byte,byte>();
                    for (int i = 1; i + 1 < p.Length; i += 2) pairs[p[i]] = p[i + 1];
                    bool updated = false;
                    for (int side = 0; side < 2; side++)
                    {
                        var codes = Protocol.EventCodes[side];
                        if (!codes.All(k => pairs.ContainsKey(k))) continue;
                        Gestures[side] = codes.Select(c => pairs[c]).ToArray();
                        updated = true;
                    }
                    return updated;
                case Feature.Eq:
                    var curve = EqCurve.FromPayload(p);
                    if (curve == null) return false;
                    Eq = curve; break;
                case Feature.Factory:
                    Factory = FilterBand.FactoryFromPayload(p); return Factory != null;
                case Feature.Serial:
                    var sn = Encoding.ASCII.GetString(p, 1, p.Length - 1).TrimEnd('\0', ' ');
                    if (sn.Length == 0 || !sn.All(c => c >= 32 && c < 127)) return false;
                    Serial = sn; break;
            }
            return true;
        }
    }
}

