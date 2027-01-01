using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.Win32;

namespace SunTheme
{
    /// <summary>One Night Light CloudStore value, plus the fields we need from its Bond payload.</summary>
    internal sealed class NightLightValue
    {
        public string KeyPath = "";
        public bool IsState;
        public byte[] Blob;
        public long Timestamp;
        public byte[] Payload;
        public bool Parsed;
        public int? Kelvin;
        public bool Preview;
        public bool ScheduleEnabled;
        public bool On;
    }

    internal sealed class NightLightSnapshot
    {
        public readonly List<NightLightValue> Values = new List<NightLightValue>();

        public int UsableSettings
        {
            get
            {
                int count = 0;
                foreach (NightLightValue value in Values)
                    if (!value.IsState && value.Parsed) count++;
                return count;
            }
        }

        public int UsableStates
        {
            get
            {
                int count = 0;
                foreach (NightLightValue value in Values)
                    if (value.IsState && value.Parsed) count++;
                return count;
            }
        }

        public bool Usable { get { return UsableSettings > 0 && UsableStates > 0; } }
    }

    /// <summary>
    /// Reads / writes the undocumented Windows Night Light CloudStore values. Windows exposes no
    /// Night Light API; the format is Bond CompactBinary v1 inside a CloudStore envelope. Only the
    /// fields we own (schedule on/off, colour temperature, preview flag, on state) are edited;
    /// every other byte is preserved.
    /// </summary>
    internal static class NightLightStore
    {
        public const string CurrentRoot =
            @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current";
        private const string DataValueName = "Data";

        public static NightLightSnapshot ReadSnapshot()
        {
            return ReadSnapshot(null);
        }

        public static NightLightSnapshot ReadSnapshot(HashSet<string> onlyKeys)
        {
            NightLightSnapshot snapshot = new NightLightSnapshot();
            try
            {
                using (RegistryKey root = Registry.CurrentUser.OpenSubKey(CurrentRoot, false))
                {
                    if (root == null) return snapshot;
                    foreach (string topName in root.GetSubKeyNames())
                    {
                        if (topName.IndexOf("bluelightreduction", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        try
                        {
                            using (RegistryKey top = root.OpenSubKey(topName, false))
                            {
                                if (top == null) continue;
                                foreach (string childName in top.GetSubKeyNames())
                                {
                                    string keyPath = CurrentRoot + "\\" + topName + "\\" + childName;
                                    if (onlyKeys != null && !onlyKeys.Contains(keyPath)) continue;
                                    try
                                    {
                                        using (RegistryKey leaf = top.OpenSubKey(childName, false))
                                        {
                                            if (leaf == null) continue;
                                            object raw = leaf.GetValue(DataValueName, null,
                                                RegistryValueOptions.DoNotExpandEnvironmentNames);
                                            byte[] blob = raw as byte[];
                                            if (blob == null || blob.Length == 0) continue;
                                            NightLightValue value = new NightLightValue();
                                            value.KeyPath = keyPath;
                                            value.IsState = topName.IndexOf("reductionstate", StringComparison.OrdinalIgnoreCase) >= 0;
                                            value.Blob = blob;
                                            BondNightLight.ParseValue(value);
                                            snapshot.Values.Add(value);
                                        }
                                    }
                                    catch
                                    {
                                        // Ignore one unreadable value; the others may still be controllable.
                                    }
                                }
                            }
                        }
                        catch
                        {
                            // Ignore one unreadable Night Light branch.
                        }
                    }
                }
            }
            catch
            {
                // CloudStore is unavailable; the caller reports Night Light as unsupported.
            }
            return snapshot;
        }

        public static bool Usable()
        {
            NightLightSnapshot snapshot = ReadSnapshot();
            return snapshot.Usable;
        }

        public static AmbientBackup CaptureBackup()
        {
            NightLightSnapshot snapshot = ReadSnapshot();
            AmbientBackup backup = new AmbientBackup();
            backup.Captured = snapshot.Values.Count > 0;
            foreach (NightLightValue value in snapshot.Values)
            {
                NightLightRecordBackup record = new NightLightRecordBackup();
                record.KeyPath = value.KeyPath;
                record.IsState = value.IsState;
                record.DataBase64 = Convert.ToBase64String(value.Blob);
                backup.Records.Add(record);
            }
            return backup;
        }

        public static byte[] ReadRaw(string keyPath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, false))
                {
                    if (key == null) return null;
                    return key.GetValue(DataValueName, null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames) as byte[];
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool WriteRaw(string keyPath, byte[] blob, bool create)
        {
            try
            {
                using (RegistryKey key = create
                    ? Registry.CurrentUser.CreateSubKey(keyPath)
                    : Registry.CurrentUser.OpenSubKey(keyPath, true))
                {
                    if (key == null) return false;
                    key.SetValue(DataValueName, blob, RegistryValueKind.Binary);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>Minimal, field-preserving Bond CompactBinary v1 codec for the Night Light records.</summary>
    internal static class BondNightLight
    {
        private const int TypeStop = 0;
        private const int TypeStopBase = 1;
        private const int TypeBool = 2;
        private const int TypeUInt8 = 3;
        private const int TypeUInt16 = 4;
        private const int TypeUInt32 = 5;
        private const int TypeUInt64 = 6;
        private const int TypeFloat = 7;
        private const int TypeDouble = 8;
        private const int TypeString = 9;
        private const int TypeStruct = 10;
        private const int TypeList = 11;
        private const int TypeSet = 12;
        private const int TypeInt8 = 14;
        private const int TypeInt16 = 15;
        private const int TypeInt32 = 16;
        private const int TypeInt64 = 17;
        private const int TypeWString = 18;

        private sealed class BondField
        {
            public int Id;
            public int Type;
            public int Start;
            public int ValueStart;
            public int End;
            public bool StopBase;
        }

        private sealed class BondReader
        {
            private readonly byte[] _buffer;
            public int Position;

            public BondReader(byte[] buffer)
            {
                _buffer = buffer;
            }

            public byte ReadByte()
            {
                if (Position >= _buffer.Length) throw new InvalidOperationException("Unexpected end of Bond data");
                return _buffer[Position++];
            }

            public ulong ReadVarint()
            {
                return BondNightLight.ReadVarint(_buffer, ref Position);
            }

            public BondField ReadField(out bool stop)
            {
                int start = Position;
                byte raw = ReadByte();
                int type = raw & 0x1F;
                int idBits = raw & 0xE0;
                stop = false;
                if (type == TypeStop)
                {
                    if (idBits != 0) throw new InvalidOperationException("Invalid Bond stop byte");
                    stop = true;
                    return null;
                }
                if (type == TypeStopBase && idBits == 0)
                    return new BondField { Id = -1, Type = TypeStopBase, Start = start, ValueStart = Position, End = Position, StopBase = true };
                int id;
                if (idBits == 0xE0) id = ReadByte() | (ReadByte() << 8);
                else if (idBits == 0xC0) id = ReadByte();
                else id = idBits >> 5;
                BondField field = new BondField();
                field.Id = id;
                field.Type = type;
                field.Start = start;
                field.ValueStart = Position;
                SkipValue(type);
                field.End = Position;
                return field;
            }

            private void SkipValue(int type)
            {
                switch (type)
                {
                    case TypeBool:
                    case TypeUInt8:
                    case TypeInt8:
                        Position += 1;
                        break;
                    case TypeUInt16:
                    case TypeUInt32:
                    case TypeUInt64:
                    case TypeInt16:
                    case TypeInt32:
                    case TypeInt64:
                        ReadVarint();
                        break;
                    case TypeFloat:
                        Position += 4;
                        break;
                    case TypeDouble:
                        Position += 8;
                        break;
                    case TypeString:
                    case TypeWString:
                        {
                            ulong length = ReadVarint();
                            ulong bytes = type == TypeWString ? length * 2UL : length;
                            if (bytes > (ulong)(_buffer.Length - Position)) throw new InvalidOperationException("Invalid Bond string");
                            Position += (int)bytes;
                            break;
                        }
                    case TypeStruct:
                        while (true)
                        {
                            bool stop;
                            BondField nested = ReadField(out stop);
                            if (stop) break;
                            if (nested == null || !nested.StopBase) { }
                        }
                        break;
                    case TypeList:
                    case TypeSet:
                        {
                            int elementType = ReadByte();
                            ulong count = ReadVarint();
                            if (count > 1000000UL) throw new InvalidOperationException("Invalid Bond list");
                            for (ulong i = 0; i < count; i++) SkipValue(elementType);
                            break;
                        }
                    default:
                        throw new InvalidOperationException("Unsupported Bond type " + type);
                }
                if (Position > _buffer.Length) throw new InvalidOperationException("Unexpected end of Bond data");
            }
        }

        public static bool TryUnwrap(byte[] blob, out long timestamp, out byte[] payload)
        {
            timestamp = 0;
            payload = null;
            try
            {
                if (blob == null || blob.Length < 13) return false;
                if (blob[0] != 0x43 || blob[1] != 0x42 || blob[2] != 0x01 || blob[3] != 0x00) return false;
                if (blob[4] != 0x0A || blob[5] != 0x02 || blob[6] != 0x01 || blob[7] != 0x00) return false;
                int p = 8;
                if (blob[p] != 0x2A || blob[p + 1] != 0x06) return false;
                p += 2;
                ulong ts = ReadVarint(blob, ref p);
                if (p + 3 > blob.Length) return false;
                if (blob[p] != 0x2A || blob[p + 1] != 0x2B || blob[p + 2] != 0x0E) return false;
                p += 3;
                ulong count = ReadVarint(blob, ref p);
                if (count > (ulong)(blob.Length - p - 3)) return false;
                int length = (int)count;
                if (p + length + 3 != blob.Length) return false;
                if (blob[p + length] != 0 || blob[p + length + 1] != 0 || blob[p + length + 2] != 0) return false;
                payload = new byte[length];
                Buffer.BlockCopy(blob, p, payload, 0, length);
                timestamp = (long)ts;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static byte[] Wrap(long timestamp, byte[] payload)
        {
            List<byte> output = new List<byte>(payload.Length + 22);
            output.AddRange(new byte[] { 0x43, 0x42, 0x01, 0x00, 0x0A, 0x02, 0x01, 0x00, 0x2A, 0x06 });
            AddVarint(output, (ulong)Math.Max(0L, timestamp));
            output.Add(0x2A);
            output.Add(0x2B);
            output.Add(0x0E);
            AddVarint(output, (ulong)payload.Length);
            output.AddRange(payload);
            output.Add(0);
            output.Add(0);
            output.Add(0);
            return output.ToArray();
        }

        public static void ParseValue(NightLightValue value)
        {
            value.Parsed = false;
            try
            {
                long ts;
                byte[] payload;
                if (!TryUnwrap(value.Blob, out ts, out payload)) return;
                value.Timestamp = ts;
                value.Payload = payload;
                List<BondField> fields;
                int stopIndex;
                if (!TryParseTop(payload, out fields, out stopIndex)) return;
                value.Parsed = true;
                foreach (BondField field in fields)
                {
                    if (field.StopBase) continue;
                    if (value.IsState)
                    {
                        if (field.Id == 0 && field.Type != TypeInt32) { value.Parsed = false; return; }
                    }
                    else
                    {
                        if (field.Id == 0)
                        {
                            if (field.Type != TypeBool) { value.Parsed = false; return; }
                            value.ScheduleEnabled = payload[field.ValueStart] != 0;
                        }
                        if (field.Id == 40)
                        {
                            if (field.Type != TypeInt16 && field.Type != TypeInt32) { value.Parsed = false; return; }
                            int p = field.ValueStart;
                            value.Kelvin = (int)ZigZagDecode(ReadVarint(payload, ref p));
                        }
                        if (field.Id == 70)
                        {
                            if (field.Type != TypeBool) { value.Parsed = false; return; }
                            value.Preview = payload[field.ValueStart] != 0;
                        }
                    }
                }
                if (value.IsState)
                {
                    foreach (BondField field in fields)
                        if (!field.StopBase && field.Id == 0) value.On = true;
                }
            }
            catch
            {
                value.Parsed = false;
            }
        }

        public static byte[] PatchSettings(byte[] payload, bool disableSchedule, int? kelvin, bool? preview, out bool changed)
        {
            changed = false;
            try
            {
                List<BondField> fields;
                int stopIndex;
                if (!TryParseTop(payload, out fields, out stopIndex)) return null;
                bool hasKelvin = false;
                bool hasPreviewField = false;
                foreach (BondField field in fields)
                {
                    if (field.StopBase) continue;
                    if (field.Id == 0 && field.Type != TypeBool) return null;
                    if (field.Id == 40)
                    {
                        if (field.Type != TypeInt16 && field.Type != TypeInt32) return null;
                        hasKelvin = true;
                    }
                    if (field.Id == 70)
                    {
                        if (field.Type != TypeBool) return null;
                        hasPreviewField = true;
                    }
                }

                List<byte> parts = new List<byte>(payload.Length + 16);
                AddRange(parts, payload, 0, 4);
                bool insertedKelvin = false;
                bool insertedPreview = false;

                foreach (BondField field in fields)
                {
                    if (field.StopBase)
                    {
                        if (kelvin.HasValue && !hasKelvin && !insertedKelvin) { AddKelvin(parts, kelvin.Value); insertedKelvin = true; }
                        if (preview == true && !hasPreviewField && !insertedPreview) { AddPreviewTrue(parts); insertedPreview = true; }
                        AddRange(parts, payload, field.Start, field.End - field.Start);
                        continue;
                    }
                    if (kelvin.HasValue && !hasKelvin && !insertedKelvin && field.Id > 40)
                    {
                        AddKelvin(parts, kelvin.Value);
                        insertedKelvin = true;
                    }
                    if (preview == true && !insertedPreview && field.Id > 70)
                    {
                        AddPreviewTrue(parts);
                        insertedPreview = true;
                    }
                    if (field.Id == 0 && disableSchedule) continue;
                    if (field.Id == 40 && kelvin.HasValue)
                    {
                        AddRange(parts, payload, field.Start, field.ValueStart - field.Start);
                        AddVarint(parts, ZigZagEncode(kelvin.Value));
                        insertedKelvin = true;
                        continue;
                    }
                    if (field.Id == 70 && preview.HasValue)
                    {
                        if (!preview.Value) continue;
                        AddRange(parts, payload, field.Start, field.ValueStart - field.Start);
                        parts.Add(1);
                        insertedPreview = true;
                        continue;
                    }
                    AddRange(parts, payload, field.Start, field.End - field.Start);
                }
                if (kelvin.HasValue && !hasKelvin && !insertedKelvin) AddKelvin(parts, kelvin.Value);
                if (preview == true && !insertedPreview) AddPreviewTrue(parts);
                parts.Add(payload[stopIndex]);
                byte[] result = parts.ToArray();
                changed = !BytesEqual(result, payload);
                return result;
            }
            catch
            {
                return null;
            }
        }

        public static byte[] PatchState(byte[] payload, bool on, out bool changed)
        {
            changed = false;
            try
            {
                List<BondField> fields;
                int stopIndex;
                if (!TryParseTop(payload, out fields, out stopIndex)) return null;
                foreach (BondField field in fields)
                {
                    if (field.StopBase) continue;
                    if (field.Id == 0 && field.Type != TypeInt32) return null;
                    if (field.Id == 10 && field.Type != TypeInt32) return null;
                    if (field.Id == 20 && field.Type != TypeUInt64) return null;
                }
                ulong filetime = (ulong)DateTime.UtcNow.ToFileTimeUtc();
                List<byte> parts = new List<byte>(payload.Length + 24);
                AddRange(parts, payload, 0, 4);
                bool done0 = !on;
                bool done10 = false;
                bool done20 = false;

                foreach (BondField field in fields)
                {
                    if (field.StopBase)
                    {
                        FlushStateFields(parts, on, filetime, ref done0, ref done10, ref done20);
                        AddRange(parts, payload, field.Start, field.End - field.Start);
                        continue;
                    }
                    FlushStateFields(parts, on, filetime, ref done0, ref done10, ref done20, field.Id);
                    if (field.Id == 0)
                    {
                        if (on)
                        {
                            AddRange(parts, payload, field.Start, field.ValueStart - field.Start);
                            parts.Add(0);
                        }
                        done0 = true;
                        continue;
                    }
                    if (field.Id == 10)
                    {
                        AddRange(parts, payload, field.Start, field.ValueStart - field.Start);
                        AddVarint(parts, ZigZagEncode(1));
                        done10 = true;
                        continue;
                    }
                    if (field.Id == 20)
                    {
                        AddRange(parts, payload, field.Start, field.ValueStart - field.Start);
                        AddVarint(parts, filetime);
                        done20 = true;
                        continue;
                    }
                    AddRange(parts, payload, field.Start, field.End - field.Start);
                }
                FlushStateFields(parts, on, filetime, ref done0, ref done10, ref done20);
                parts.Add(payload[stopIndex]);
                byte[] result = parts.ToArray();
                changed = !BytesEqual(result, payload);
                return result;
            }
            catch
            {
                return null;
            }
        }

        private static void FlushStateFields(List<byte> parts, bool on, ulong filetime,
            ref bool done0, ref bool done10, ref bool done20)
        {
            FlushStateFields(parts, on, filetime, ref done0, ref done10, ref done20, int.MaxValue);
        }

        private static void FlushStateFields(List<byte> parts, bool on, ulong filetime,
            ref bool done0, ref bool done10, ref bool done20, int beforeId)
        {
            if (!done0 && on && beforeId > 0)
            {
                parts.AddRange(FieldHeader(0, TypeInt32));
                parts.Add(0);
                done0 = true;
            }
            if (!done10 && beforeId > 10)
            {
                parts.AddRange(FieldHeader(10, TypeInt32));
                AddVarint(parts, ZigZagEncode(1));
                done10 = true;
            }
            if (!done20 && beforeId > 20)
            {
                parts.AddRange(FieldHeader(20, TypeUInt64));
                AddVarint(parts, filetime);
                done20 = true;
            }
        }

        private static bool TryParseTop(byte[] payload, out List<BondField> fields, out int stopIndex)
        {
            fields = new List<BondField>();
            stopIndex = -1;
            try
            {
                if (payload == null || payload.Length < 5) return false;
                if (payload[0] != 0x43 || payload[1] != 0x42 || payload[2] != 0x01 || payload[3] != 0x00) return false;
                BondReader reader = new BondReader(payload);
                reader.Position = 4;
                while (true)
                {
                    int start = reader.Position;
                    bool stop;
                    BondField field = reader.ReadField(out stop);
                    if (stop) { stopIndex = start; return true; }
                    fields.Add(field);
                }
            }
            catch
            {
                return false;
            }
        }

        private static byte[] FieldHeader(int id, int type)
        {
            if (id >= 0 && id <= 7) return new byte[] { (byte)(type | (id << 5)) };
            if (id >= 0 && id <= 255) return new byte[] { (byte)(type | 0xC0), (byte)id };
            return new byte[] { (byte)(type | 0xE0), (byte)(id & 0xFF), (byte)((id >> 8) & 0xFF) };
        }

        private static void AddKelvin(List<byte> parts, int kelvin)
        {
            parts.AddRange(FieldHeader(40, TypeInt16));
            AddVarint(parts, ZigZagEncode(kelvin));
        }

        private static void AddPreviewTrue(List<byte> parts)
        {
            parts.AddRange(FieldHeader(70, TypeBool));
            parts.Add(1);
        }

        private static void AddRange(List<byte> parts, byte[] buffer, int start, int count)
        {
            for (int i = 0; i < count; i++) parts.Add(buffer[start + i]);
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static void AddVarint(List<byte> output, ulong value)
        {
            do
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;
                if (value != 0) b |= 0x80;
                output.Add(b);
            } while (value != 0);
        }

        public static ulong ReadVarint(byte[] buffer, ref int position)
        {
            ulong value = 0;
            int shift = 0;
            while (true)
            {
                if (position >= buffer.Length) throw new InvalidOperationException("Invalid varint");
                byte b = buffer[position++];
                value |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return value;
                shift += 7;
                if (shift > 63) throw new InvalidOperationException("Varint overflow");
            }
        }

        public static ulong ZigZagEncode(long value)
        {
            return (ulong)((value << 1) ^ (value >> 63));
        }

        public static long ZigZagDecode(ulong value)
        {
            return (long)((value >> 1) ^ (ulong)-(long)(value & 1UL));
        }
    }

    /// <summary>
    /// Applies Night Light settings/state as one long-running handle. Timestamps always move
    /// above the stored value and above our own previous writes, and a first settings write per
    /// record uses the 699 s startup margin. Long transitions use plain temperature writes with a
    /// brief preview pulse at the start and about once a minute, following the observed Windows
    /// 11 (build 26300) writer rules.
    /// </summary>
    internal sealed class NightLightController
    {
        private const long StartupMarginSeconds = 699;
        private readonly HashSet<string> _onlyKeys;
        private readonly Dictionary<string, long> _highest = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _marginUsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private DateTime _lastPreviewUtc = DateTime.MinValue;
        private bool _needPreview = true;
        private readonly List<string> _errors = new List<string>();

        public NightLightController()
            : this(null)
        {
        }

        public NightLightController(HashSet<string> onlyKeys)
        {
            _onlyKeys = onlyKeys;
        }

        public bool IsUsable()
        {
            NightLightSnapshot snapshot = NightLightStore.ReadSnapshot(_onlyKeys);
            return snapshot.Usable;
        }

        /// <summary>Applies one target. Returns error descriptions; an empty list means success.</summary>
        public List<string> Apply(int targetKelvin, bool targetOn, bool forceDirect)
        {
            _errors.Clear();
            try
            {
                if (targetKelvin < 3000) targetKelvin = 3000;
                if (targetKelvin > 6500) targetKelvin = 6500;
                NightLightSnapshot snapshot = NightLightStore.ReadSnapshot(_onlyKeys);
                List<NightLightValue> settings = Collect(snapshot, false);
                List<NightLightValue> states = Collect(snapshot, true);
                if (settings.Count == 0 || states.Count == 0)
                {
                    _errors.Add("Night Light settings or state values are unavailable.");
                    return new List<string>(_errors);
                }
                bool anySettingsDiffer = false;
                foreach (NightLightValue value in settings)
                {
                    if (!value.Kelvin.HasValue || value.Kelvin.Value != targetKelvin ||
                        value.Preview || value.ScheduleEnabled)
                    {
                        anySettingsDiffer = true;
                        break;
                    }
                }
                bool anyStateMismatch = false;
                foreach (NightLightValue value in states)
                    if (value.On != targetOn) { anyStateMismatch = true; break; }

                if (!targetOn)
                {
                    if (anySettingsDiffer)
                        WriteSettingsPlain(settings, targetKelvin);
                    if (anyStateMismatch)
                        WriteStates(states, false);
                    _needPreview = true;
                    return new List<string>(_errors);
                }

                bool allOff = true;
                foreach (NightLightValue value in states) if (value.On) { allOff = false; break; }
                if (allOff)
                {
                    if (anySettingsDiffer || forceDirect)
                        WriteSettingsPlain(settings, targetKelvin);
                    WriteStates(states, true);
                    _needPreview = true;
                    return new List<string>(_errors);
                }

                bool updateTemp = anySettingsDiffer || forceDirect;
                if (updateTemp)
                {
                    DateTime now = DateTime.UtcNow;
                    bool preview = forceDirect || _needPreview || HasPreview(settings) ||
                                   (now - _lastPreviewUtc) > TimeSpan.FromMinutes(1);
                    if (preview)
                    {
                        ApplyTemperatureWithPreview(targetKelvin);
                        _lastPreviewUtc = now;
                        _needPreview = false;
                    }
                    else
                    {
                        WriteSettingsPlain(settings, targetKelvin);
                    }
                }
                if (anyStateMismatch)
                {
                    List<NightLightValue> offStates = new List<NightLightValue>();
                    foreach (NightLightValue value in states) if (!value.On) offStates.Add(value);
                    if (offStates.Count > 0)
                    {
                        WriteStates(offStates, true);
                        _needPreview = true;
                    }
                }
            }
            catch (Exception ex)
            {
                _errors.Add("Night Light: " + ex.Message);
            }
            return new List<string>(_errors);
        }

        private static List<NightLightValue> Collect(NightLightSnapshot snapshot, bool states)
        {
            List<NightLightValue> list = new List<NightLightValue>();
            foreach (NightLightValue value in snapshot.Values)
                if (value.IsState == states && value.Parsed) list.Add(value);
            return list;
        }

        private static bool HasPreview(List<NightLightValue> settings)
        {
            foreach (NightLightValue value in settings) if (value.Preview) return true;
            return false;
        }

        private void WriteSettingsPlain(List<NightLightValue> settings, int kelvin)
        {
            foreach (NightLightValue value in settings)
            {
                bool changed;
                byte[] patched = BondNightLight.PatchSettings(value.Payload, true, kelvin, false, out changed);
                if (patched == null)
                {
                    _errors.Add("Night Light settings schema is not recognized.");
                    continue;
                }
                if (!changed) continue;
                long ts = NextSettingsTimestamp(value);
                if (NightLightStore.WriteRaw(value.KeyPath, BondNightLight.Wrap(ts, patched), false))
                {
                    _highest[value.KeyPath] = ts;
                    _marginUsed.Add(value.KeyPath);
                }
                else
                {
                    _errors.Add("Could not write Night Light settings.");
                }
            }
        }

        private void ApplyTemperatureWithPreview(int kelvin)
        {
            NightLightSnapshot snapshot = NightLightStore.ReadSnapshot(_onlyKeys);
            List<NightLightValue> settings = Collect(snapshot, false);
            foreach (NightLightValue value in settings)
            {
                bool changed;
                byte[] patched = BondNightLight.PatchSettings(value.Payload, true, kelvin, true, out changed);
                if (patched == null) { _errors.Add("Night Light settings schema is not recognized."); continue; }
                long ts = NextSettingsTimestamp(value);
                if (NightLightStore.WriteRaw(value.KeyPath, BondNightLight.Wrap(ts, patched), false))
                {
                    _highest[value.KeyPath] = ts;
                    _marginUsed.Add(value.KeyPath);
                }
                else _errors.Add("Could not write Night Light settings.");
            }
            Thread.Sleep(60);
            NightLightSnapshot fresh = NightLightStore.ReadSnapshot(_onlyKeys);
            foreach (NightLightValue value in Collect(fresh, false))
            {
                if (!value.Preview) continue;
                int keepKelvin = value.Kelvin.HasValue ? value.Kelvin.Value : kelvin;
                bool changed;
                byte[] patched = BondNightLight.PatchSettings(value.Payload, true, keepKelvin, false, out changed);
                if (patched == null) continue;
                long ts = NextSettingsTimestamp(value);
                if (NightLightStore.WriteRaw(value.KeyPath, BondNightLight.Wrap(ts, patched), false))
                {
                    _highest[value.KeyPath] = ts;
                    _marginUsed.Add(value.KeyPath);
                }
                else _errors.Add("Could not clear the Night Light preview flag.");
            }
        }

        private void WriteStates(List<NightLightValue> states, bool on)
        {
            foreach (NightLightValue value in states)
            {
                bool changed;
                byte[] patched = BondNightLight.PatchState(value.Payload, on, out changed);
                if (patched == null)
                {
                    _errors.Add("Night Light state schema is not recognized.");
                    continue;
                }
                long ts = NextStateTimestamp(value);
                if (NightLightStore.WriteRaw(value.KeyPath, BondNightLight.Wrap(ts, patched), false))
                    _highest[value.KeyPath] = ts;
                else
                    _errors.Add("Could not write Night Light state.");
            }
        }

        private long NextSettingsTimestamp(NightLightValue value)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long highest;
            _highest.TryGetValue(value.KeyPath, out highest);
            long ts = Math.Max(now, Math.Max(value.Timestamp + 2, highest + 2));
            if (!_marginUsed.Contains(value.KeyPath))
                ts = Math.Max(ts, value.Timestamp + StartupMarginSeconds + 2);
            return ts;
        }

        private long NextStateTimestamp(NightLightValue value)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long highest;
            _highest.TryGetValue(value.KeyPath, out highest);
            return Math.Max(now, Math.Max(value.Timestamp + 2, highest + 2));
        }

        /// <summary>Puts every captured Night Light value back, with a fresh envelope timestamp.</summary>
        public List<string> RestoreBackup(AmbientBackup backup)
        {
            _errors.Clear();
            if (backup == null || backup.Records.Count == 0) return new List<string>(_errors);
            try
            {
                // Settings first so the original state (possibly on) starts at the original temperature.
                foreach (NightLightRecordBackup record in backup.Records)
                    if (!record.IsState) RestoreRecord(record);
                foreach (NightLightRecordBackup record in backup.Records)
                    if (record.IsState) RestoreRecord(record);
            }
            catch (Exception ex)
            {
                _errors.Add("Night Light restore: " + ex.Message);
            }
            return new List<string>(_errors);
        }

        private void RestoreRecord(NightLightRecordBackup record)
        {
            byte[] original;
            try { original = Convert.FromBase64String(record.DataBase64); }
            catch { _errors.Add("Night Light backup is corrupt."); return; }
            long originalTs;
            byte[] payload;
            if (!BondNightLight.TryUnwrap(original, out originalTs, out payload))
            {
                _errors.Add("Night Light backup could not be decoded.");
                return;
            }
            byte[] current = NightLightStore.ReadRaw(record.KeyPath);
            long currentTs = 0;
            if (current != null)
            {
                byte[] ignored;
                long ts;
                if (BondNightLight.TryUnwrap(current, out ts, out ignored)) currentTs = ts;
            }
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long highest;
            _highest.TryGetValue(record.KeyPath, out highest);
            long next = Math.Max(now, Math.Max(currentTs + 2, highest + 2));
            if (!record.IsState && !_marginUsed.Contains(record.KeyPath))
                next = Math.Max(next, currentTs + StartupMarginSeconds + 2);
            if (NightLightStore.WriteRaw(record.KeyPath, BondNightLight.Wrap(next, payload), true))
            {
                _highest[record.KeyPath] = next;
                if (!record.IsState) _marginUsed.Add(record.KeyPath);
            }
            else
            {
                _errors.Add("Could not restore a Night Light value.");
            }
        }
    }
}
