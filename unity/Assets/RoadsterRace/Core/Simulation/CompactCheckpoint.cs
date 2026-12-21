using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using R = RoadsterRace.Core.Vehicle.VehicleRules;

namespace RoadsterRace.Core.Simulation
{
    /// <summary>
    /// NET-02.4: a compact, lossless binary form of one race between two ticks (the H[k] of docs/NET_PROTOCOL_V1.md
    /// sections 7 and 8) for a race built from the same lines, circuit, laps and grid rotation. It holds every field
    /// stateHash v1 covers and each car's CPU pace limit, which the hash does not cover but the next steps read. The layout
    /// is described in dotnet/README.md. <see cref="Restore"/> checks everything before it changes the race.
    /// </summary>
    public static class CompactCheckpoint
    {
        public const int Version = 1;

        private const byte Magic = 0xC1;
        private const int HeaderBytes = 16, ChecksumAt = 12, NumberFields = 45, Literal = 255, NoGhostPairs = 255;

        public static byte[] Encode(LocalRace race)
        {
            if (race == null) throw new ArgumentNullException(nameof(race));
            var snapshot = race.Snapshot();
            var table = Table(race.Track);
            var bytes = new List<byte> { Magic, Version, (byte)snapshot.Cars.Length, (byte)race.LapCount };
            Fixed(bytes, StateHash.Compute(snapshot), 8);
            Fixed(bytes, 0, 4);
            Value(bytes, snapshot.Tick);
            Value(bytes, snapshot.Contacts.Count);
            Pairs(bytes, snapshot.Contacts.LastImpact);
            Pairs(bytes, snapshot.Contacts.LastScrape);
            var ghosts = snapshot.Contacts.GhostPairs;
            if (ghosts == null) bytes.Add(NoGhostPairs);
            else
            {
                bytes.Add((byte)ghosts.Count);
                foreach (string key in ghosts.OrderBy(k => k, StringComparer.Ordinal)) bytes.Add(Pair(key));
            }
            for (int i = 0; i < snapshot.Cars.Length; i++)
            {
                var writer = new CarCodec(table);
                double pace = race.Cars[i].PaceLimit;
                Car(writer, snapshot.Cars[i], ref pace, snapshot.Tick);
                writer.AppendTo(bytes);
            }
            var result = bytes.ToArray();
            uint check = Checksum(race.Track, result);
            for (int i = 0; i < 4; i++) result[ChecksumAt + i] = (byte)(check >> (8 * i));
            return result;
        }

        /// <summary>
        /// Puts a checkpoint into <paramref name="race"/> and drops pending events. A truncated, altered or foreign one
        /// (another circuit, seat count or lap count) throws <see cref="FormatException"/> and leaves the race unchanged.
        /// </summary>
        public static void Restore(LocalRace race, byte[] data)
        {
            if (race == null) throw new ArgumentNullException(nameof(race));
            if (data == null || data.Length < HeaderBytes || data[0] != Magic) throw new FormatException("Not a race checkpoint.");
            if (data[1] != Version) throw new FormatException("Unsupported race checkpoint version.");
            if (data[2] != race.Cars.Count || data[3] != race.LapCount) throw new FormatException("The checkpoint is for another race.");
            var reader = new Reader(data, ChecksumAt);
            if ((uint)reader.Fixed(4) != Checksum(race.Track, data)) throw new FormatException("The checkpoint is damaged or for another circuit.");
            ulong hash = new Reader(data, 4).Fixed(8);

            var table = Table(race.Track);
            var snapshot = new RaceSnapshot { Tick = reader.Value(), Cars = new RacerCheckpoint[race.Cars.Count] };
            snapshot.Contacts.Count = reader.Value();
            Pairs(reader, snapshot.Contacts.LastImpact, race.Cars.Count);
            Pairs(reader, snapshot.Contacts.LastScrape, race.Cars.Count);
            int ghosts = reader.Byte();
            if (ghosts != NoGhostPairs)
            {
                snapshot.Contacts.GhostPairs = new HashSet<string>(StringComparer.Ordinal);
                for (int g = 0; g < ghosts; g++) snapshot.Contacts.GhostPairs.Add(Key(reader.Byte(), race.Cars.Count));
            }
            var paces = new double[race.Cars.Count];
            for (int i = 0; i < paces.Length; i++)
            {
                snapshot.Cars[i] = new RacerCheckpoint();
                Car(new CarCodec(table, reader), snapshot.Cars[i], ref paces[i], snapshot.Tick);
            }
            if (!reader.AtEnd) throw new FormatException("The checkpoint has trailing bytes.");
            if (StateHash.Compute(snapshot) != hash) throw new FormatException("The checkpoint does not match its state hash.");

            race.Restore(snapshot);
            for (int i = 0; i < paces.Length; i++) race.Cars[i].SetPaceLimit(paces[i]);
        }

        // The one field list, read or written by the codec, so both directions always agree. The second argument of
        // Number is the value that costs no bytes.
        private static void Car(CarCodec c, RacerCheckpoint car, ref double pace, double raceTick)
        {
            var s = car.State;
            s.Drifting = c.Flag(s.Drifting);
            s.Finished = c.Flag(s.Finished);
            s.RecoveryWaiting = c.Flag(s.RecoveryWaiting);
            car.QueuedThrust = c.Flag(car.QueuedThrust);
            car.QueuedHop = c.Flag(car.QueuedHop);
            car.InvalidFlight = c.Flag(car.InvalidFlight);
            car.GridPending = c.Flag(car.GridPending);

            s.FlightOrigin = c.Text(s.FlightOrigin);
            s.Movement = c.Text(s.Movement);
            s.ActiveJump = c.Text(s.ActiveJump);
            s.Surface = c.Text(s.Surface);
            s.SupportSectionId = c.Text(s.SupportSectionId);
            s.SupportSurfaceId = c.Text(s.SupportSurfaceId);
            s.IntendedLandingSurfaceId = c.Text(s.IntendedLandingSurfaceId);
            var position = s.Position;
            var velocity = s.Velocity;
            position.SectionId = c.Text(position.SectionId);
            velocity.SectionId = c.Text(velocity.SectionId);

            s.LapTimes = c.Times(s.LapTimes);

            s.Tick = c.Number(s.Tick, raceTick);
            s.Time = c.Number(s.Time, s.Tick * R.Dt);
            s.Distance = c.Number(s.Distance, 0);
            s.Speed = c.Number(s.Speed, 0);
            s.Lap = c.Number(s.Lap, 1);
            s.LapStartedAt = c.Number(s.LapStartedAt, 0);
            s.ThrustUntil = c.Number(s.ThrustUntil, -1);
            s.ThrustReadyAt = c.Number(s.ThrustReadyAt, 0);
            s.HopReadyAt = c.Number(s.HopReadyAt, 0);
            s.HopCount = c.Number(s.HopCount, 0);
            s.FlightStartedAt = c.Number(s.FlightStartedAt, -1);
            position.X = c.Number(position.X, 0);
            position.Z = c.Number(position.Z, 0);
            position.Y = c.Optional(position.Y);
            position.CourseProgress = c.Optional(position.CourseProgress);
            s.Elevation = c.Number(s.Elevation, 0);
            s.VerticalVelocity = c.Number(s.VerticalVelocity, 0);
            velocity.X = c.Number(velocity.X, 0);
            velocity.Z = c.Number(velocity.Z, 0);
            velocity.Y = c.Optional(velocity.Y);
            velocity.CourseProgress = c.Optional(velocity.CourseProgress);
            s.Position = position;
            s.Velocity = velocity;
            s.Heading = c.Number(s.Heading, 0);
            s.SteeringRate = c.Number(s.SteeringRate, 0);
            s.Acceleration = c.Number(s.Acceleration, 0);
            s.DesiredSpeed = c.Number(s.DesiredSpeed, 0);
            s.SlipAngle = c.Number(s.SlipAngle, 0);
            s.LineError = c.Number(s.LineError, 0);
            s.DriftCount = c.Number(s.DriftCount, 0);
            s.SandAmount = c.Number(s.SandAmount, 0);
            s.Checkpoint = c.Number(s.Checkpoint, 1);
            s.ThrustCount = c.Number(s.ThrustCount, 0);
            s.FinishTime = c.Optional(s.FinishTime);
            s.CollisionCount = c.Number(s.CollisionCount, 0);
            s.RecoveryCount = c.Number(s.RecoveryCount, 0);
            s.RecoveringUntil = c.Number(s.RecoveringUntil, -1);
            car.LastSafeDistance = c.Number(car.LastSafeDistance, s.Distance);
            car.StuckTicks = c.Number(car.StuckTicks, 0);
            car.LastCollisionTick = c.Number(car.LastCollisionTick, -1000);
            car.CollisionNearbyUntil = c.Number(car.CollisionNearbyUntil, -1);
            car.ProgressAnchor = c.Number(car.ProgressAnchor, 0);
            car.LastRecoveryDistance = c.Optional(car.LastRecoveryDistance);
            car.LapIncidents.BarrierContacts = c.Number(car.LapIncidents.BarrierContacts, 0);
            car.LapIncidents.CarContacts = c.Number(car.LapIncidents.CarContacts, 0);
            car.LapIncidents.Recoveries = c.Number(car.LapIncidents.Recoveries, 0);
            pace = c.Number(pace, double.PositiveInfinity);
            c.Done();
        }

        /// <summary>Strings the state usually holds, in an order both ends derive from the circuit; others travel as text.</summary>
        private static List<string> Table(TrackDefinition track)
        {
            var ids = new List<string>();
            if (track.Sections != null) ids.AddRange(track.Sections.Select(x => x.Id));
            if (track.Supports != null) ids.AddRange(track.Supports.Select(x => x.Id));
            if (track.WaterOpenings != null) ids.AddRange(track.WaterOpenings.Select(x => x.Id));
            if (track.Decks != null) ids.AddRange(track.Decks.Select(x => x.Id));
            if (track.Jumps != null) foreach (var j in track.Jumps) { ids.Add(j.Id); ids.Add(j.LandingSurfaceId); }
            if (track.HopShortcuts != null) ids.AddRange(track.HopShortcuts.Select(x => x.Id));
            return new[] { "grounded", "airborne", "falling", "hop", "fall", "ski", "crest", "ramp", "asphalt", "sand", "packed-dirt", "packed-snow", "deep-snow" }
                .Concat(ids.Where(id => id != null).OrderBy(id => id, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal).Take(Literal - 1).ToList();
        }

        // FNV-1a 32 over the circuit and every byte but the checksum itself: any single altered byte changes it.
        private static uint Checksum(TrackDefinition track, byte[] data)
        {
            uint hash = 2166136261u;
            void Feed(byte b) => hash = unchecked((hash ^ b) * 16777619u);
            foreach (byte b in Encoding.UTF8.GetBytes(track.Id + "@" + track.Version.ToString(CultureInfo.InvariantCulture))) Feed(b);
            for (int i = 0; i < data.Length; i++)
                if (i < ChecksumAt || i >= HeaderBytes) Feed(data[i]);
            return hash;
        }

        private static void Fixed(List<byte> bytes, ulong value, int count)
        {
            for (int i = 0; i < count; i++) bytes.Add((byte)(value >> (8 * i)));
        }

        private static void Varint(List<byte> bytes, ulong value)
        {
            for (; value >= 0x80; value >>= 7) bytes.Add((byte)(value | 0x80));
            bytes.Add((byte)value);
        }

        // 1 = integer (zigzag varint), 2 = exactly a float32, 3 = float64; all keep the exact bits, -0 included.
        private static int Number(List<byte> bytes, double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            if (value > int.MinValue && value < int.MaxValue && Math.Truncate(value) == value && BitConverter.DoubleToInt64Bits((long)value) == bits)
            {
                long whole = (long)value;
                Varint(bytes, unchecked((ulong)((whole << 1) ^ (whole >> 63))));
                return 1;
            }
            float single = (float)value;
            if (BitConverter.DoubleToInt64Bits(single) == bits)
            {
                Fixed(bytes, unchecked((uint)BitConverter.SingleToInt32Bits(single)), 4);
                return 2;
            }
            Fixed(bytes, unchecked((ulong)bits), 8);
            return 3;
        }

        private static void Value(List<byte> bytes, double value)
        {
            int at = bytes.Count;
            bytes.Add(0);
            bytes[at] = (byte)Number(bytes, value);
        }

        private static byte Pair(string key)
        {
            int colon = key.IndexOf(':');
            int i = int.Parse(key.Substring(0, colon), CultureInfo.InvariantCulture);
            int j = int.Parse(key.Substring(colon + 1), CultureInfo.InvariantCulture);
            return (byte)((i << 4) | j);
        }

        private static string Key(int pair, int cars)
        {
            int i = pair >> 4, j = pair & 15;
            if (i >= j || j >= cars) throw new FormatException("The checkpoint names an impossible car pair.");
            return RaceStepper.PairKey(i, j);
        }

        // Contact times are substep clocks (tick * dt + sub * dt / 2): stored as the substep index when that is exact.
        private static double SubstepTime(long index) => (index >> 1) * R.Dt + (index & 1) * (R.Dt / 2);

        private static void Pairs(List<byte> bytes, Dictionary<string, double> pairs)
        {
            bytes.Add((byte)pairs.Count);
            foreach (string key in pairs.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                double time = pairs[key];
                bytes.Add(Pair(key));
                double near = Math.Floor(time / (R.Dt / 2) + 0.5);
                if (near >= 0 && near < int.MaxValue && BitConverter.DoubleToInt64Bits(SubstepTime((long)near)) == BitConverter.DoubleToInt64Bits(time))
                    Varint(bytes, (ulong)near + 1);
                else
                {
                    bytes.Add(0);
                    Fixed(bytes, unchecked((ulong)BitConverter.DoubleToInt64Bits(time)), 8);
                }
            }
        }

        private static void Pairs(Reader reader, Dictionary<string, double> pairs, int cars)
        {
            for (int n = reader.Byte(); n > 0; n--)
            {
                string key = Key(reader.Byte(), cars);
                ulong code = reader.Varint();
                pairs[key] = code == 0 ? reader.Double() : SubstepTime((long)(code - 1));
            }
        }

        private sealed class Reader
        {
            private readonly byte[] data;
            private int at;
            public Reader(byte[] data, int at) { this.data = data; this.at = at; }
            public bool AtEnd => at == data.Length;

            public byte Byte()
            {
                if (at >= data.Length) throw new FormatException("The checkpoint is truncated.");
                return data[at++];
            }

            public ulong Fixed(int count)
            {
                ulong value = 0;
                for (int i = 0; i < count; i++) value |= (ulong)Byte() << (8 * i);
                return value;
            }

            public ulong Varint()
            {
                ulong value = 0;
                for (int shift = 0; shift < 64; shift += 7)
                {
                    byte b = Byte();
                    value |= (ulong)(b & 0x7f) << shift;
                    if (b < 0x80) return value;
                }
                throw new FormatException("The checkpoint has an over-long number.");
            }

            public double Double() => BitConverter.Int64BitsToDouble(unchecked((long)Fixed(8)));

            public double Number(int kind)
            {
                if (kind == 1) { ulong z = Varint(); return unchecked((long)(z >> 1) ^ -(long)(z & 1)); }
                if (kind == 2) return BitConverter.Int32BitsToSingle(unchecked((int)Fixed(4)));
                if (kind == 3) return Double();
                throw new FormatException("The checkpoint has an unknown number form.");
            }

            public double Value() => Number(Byte());
        }

        /// <summary>
        /// One car's record: flags byte, string mask (u16) and strings, lap times, a two-bit form per number field, then the
        /// number payloads. Writing collects the parts; reading parses the first three at once.
        /// </summary>
        private sealed class CarCodec
        {
            private const int TextFields = 9;
            private readonly List<string> table;
            private readonly Reader reader;
            private readonly List<byte> texts = new List<byte>(), payload = new List<byte>();
            private readonly byte[] forms = new byte[(NumberFields + 3) / 4];
            private readonly string[] read = new string[TextFields];
            private readonly double[] times;
            private int flags, flag, mask, text, field;
            private double[] written;

            public CarCodec(List<string> table) => this.table = table;

            public CarCodec(List<string> table, Reader reader)
            {
                this.table = table;
                this.reader = reader;
                flags = reader.Byte();
                mask = (int)reader.Fixed(2);
                for (int i = 0; i < TextFields; i++)
                {
                    if ((mask & (1 << i)) == 0) continue;
                    int index = reader.Byte();
                    if (index == Literal)
                    {
                        var raw = new byte[reader.Byte()];
                        for (int b = 0; b < raw.Length; b++) raw[b] = reader.Byte();
                        read[i] = Encoding.UTF8.GetString(raw);
                    }
                    else if (index < table.Count) read[i] = table[index];
                    else throw new FormatException("The checkpoint names an unknown string.");
                }
                times = new double[reader.Byte()];
                for (int i = 0; i < times.Length; i++) times[i] = reader.Double();
                for (int i = 0; i < forms.Length; i++) forms[i] = reader.Byte();
            }

            public bool Flag(bool value)
            {
                int bit = 1 << flag++;
                if (reader != null) return (flags & bit) != 0;
                if (value) flags |= bit;
                return value;
            }

            public string Text(string value)
            {
                int slot = text++;
                if (reader != null) return read[slot];
                if (value == null) return null;
                mask |= 1 << slot;
                int index = table.IndexOf(value);
                if (index >= 0) texts.Add((byte)index);
                else
                {
                    var raw = Encoding.UTF8.GetBytes(value);
                    if (raw.Length > 255) throw new InvalidOperationException("A state string is too long for a checkpoint.");
                    texts.Add(Literal);
                    texts.Add((byte)raw.Length);
                    texts.AddRange(raw);
                }
                return value;
            }

            public double[] Times(double[] value)
            {
                if (reader != null) return times;
                written = value;
                return value;
            }

            public double Number(double value, double fallback)
            {
                int at = field++;
                if (reader != null)
                {
                    int kind = (forms[at / 4] >> (at % 4 * 2)) & 3;
                    return kind == 0 ? fallback : reader.Number(kind);
                }
                if (BitConverter.DoubleToInt64Bits(value) != BitConverter.DoubleToInt64Bits(fallback)) Form(at, CompactCheckpoint.Number(payload, value));
                return value;
            }

            public double? Optional(double? value)
            {
                int at = field++;
                if (reader != null)
                {
                    int kind = (forms[at / 4] >> (at % 4 * 2)) & 3;
                    return kind == 0 ? (double?)null : reader.Number(kind);
                }
                if (value.HasValue) Form(at, CompactCheckpoint.Number(payload, value.Value));
                return value;
            }

            private void Form(int at, int kind) => forms[at / 4] |= (byte)(kind << (at % 4 * 2));

            public void Done()
            {
                if (field != NumberFields || text != TextFields) throw new InvalidOperationException("The checkpoint field list changed.");
            }

            public void AppendTo(List<byte> bytes)
            {
                bytes.Add((byte)flags);
                Fixed(bytes, (ulong)mask, 2);
                bytes.AddRange(texts);
                bytes.Add((byte)written.Length);
                foreach (double time in written) Fixed(bytes, unchecked((ulong)BitConverter.DoubleToInt64Bits(time)), 8);
                bytes.AddRange(forms);
                bytes.AddRange(payload);
            }
        }
    }
}
