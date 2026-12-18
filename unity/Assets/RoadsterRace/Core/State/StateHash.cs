using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RoadsterRace.Core.State
{
    public static class StateHash
    {
        public const int Version = 1;

        public static string ComputeHex(RaceSnapshot snapshot) => Compute(snapshot).ToString("x16", CultureInfo.InvariantCulture);

        public static ulong Compute(RaceSnapshot snapshot)
        {
            var hash = new HashWriter(0xcbf29ce484222325UL);
            hash.Number(snapshot.Tick);
            hash.Number(snapshot.Contacts.Count);
            hash.ContactPairs(snapshot.Contacts.LastImpact);
            hash.ContactPairs(snapshot.Contacts.LastScrape);
            hash.GhostPairs(snapshot.Contacts.GhostPairs);
            hash.UInt32((uint)snapshot.Cars.Length);
            foreach (var car in snapshot.Cars) WriteCar(ref hash, car);
            return hash.Value;
        }

        private static void WriteCar(ref HashWriter hash, RacerCheckpoint car)
        {
            var state = car.State;
            hash.Number(state.Tick);
            hash.Number(state.Time);
            hash.Number(state.Distance);
            hash.Number(state.Speed);
            hash.Number(state.Lap);
            hash.Array(state.LapTimes.Length);
            foreach (double time in state.LapTimes) hash.Number(time);
            hash.Number(state.LapStartedAt);
            hash.Number(state.ThrustUntil);
            hash.Number(state.ThrustReadyAt);
            hash.Number(state.HopReadyAt);
            hash.Number(state.HopCount);
            hash.String(state.FlightOrigin);
            hash.Number(state.FlightStartedAt);
            hash.Point(state.Position);
            hash.Number(state.Elevation);
            hash.Number(state.VerticalVelocity);
            hash.String(state.Movement);
            hash.String(state.ActiveJump);
            hash.Point(state.Velocity);
            hash.Number(state.Heading);
            hash.Number(state.SteeringRate);
            hash.Number(state.Acceleration);
            hash.Number(state.DesiredSpeed);
            hash.Number(state.SlipAngle);
            hash.Number(state.LineError);
            hash.Boolean(state.Drifting);
            hash.Number(state.DriftCount);
            hash.Number(state.SandAmount);
            hash.String(state.Surface);
            hash.String(state.SupportSectionId);
            hash.String(state.SupportSurfaceId);
            hash.String(state.IntendedLandingSurfaceId);
            hash.Number(state.Checkpoint);
            hash.Number(state.ThrustCount);
            hash.Boolean(state.Finished);
            hash.OptionalNumber(state.FinishTime);
            hash.Number(state.CollisionCount);
            hash.Number(state.RecoveryCount);
            hash.Number(state.RecoveringUntil);
            hash.Boolean(state.RecoveryWaiting);
            hash.Boolean(car.QueuedThrust);
            hash.Boolean(car.QueuedHop);
            hash.Number(car.LastSafeDistance);
            hash.Number(car.StuckTicks);
            hash.Number(car.LastCollisionTick);
            hash.Number(car.CollisionNearbyUntil);
            hash.Number(car.ProgressAnchor);
            hash.Boolean(car.InvalidFlight);
            hash.OptionalNumber(car.LastRecoveryDistance);
            hash.Boolean(car.GridPending);
            hash.Number(car.LapIncidents.BarrierContacts);
            hash.Number(car.LapIncidents.CarContacts);
            hash.Number(car.LapIncidents.Recoveries);
        }

        private struct HashWriter
        {
            private const byte NullTag = 0, NumberTag = 1, FalseTag = 2, TrueTag = 3, StringTag = 4, ArrayTag = 5, ObjectTag = 6;
            public ulong Value { get; private set; }

            public HashWriter(ulong value) => Value = value;

            private void Byte(byte value) => Value = unchecked((Value ^ value) * 0x100000001b3UL);

            public void UInt32(uint value)
            {
                for (int shift = 0; shift < 32; shift += 8) Byte(unchecked((byte)(value >> shift)));
            }

            public void Number(double value)
            {
                Byte(NumberTag);
                ulong bits = double.IsNaN(value) ? 0x7ff8000000000000UL : unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
                for (int shift = 0; shift < 64; shift += 8) Byte(unchecked((byte)(bits >> shift)));
            }

            public void OptionalNumber(double? value)
            {
                if (value.HasValue) Number(value.Value);
                else Byte(NullTag);
            }

            public void Boolean(bool value) => Byte(value ? TrueTag : FalseTag);

            public void String(string value)
            {
                if (value == null)
                {
                    Byte(NullTag);
                    return;
                }

                Byte(StringTag);
                int length = Encoding.UTF8.GetByteCount(value);
                UInt32((uint)length);
                Span<byte> bytes = length <= 256 ? stackalloc byte[length] : new byte[length];
                Encoding.UTF8.GetBytes(value.AsSpan(), bytes);
                foreach (byte item in bytes) Byte(item);
            }

            public void Array(int count)
            {
                Byte(ArrayTag);
                UInt32((uint)count);
            }

            public void Point(StatePoint point)
            {
                Byte(ObjectTag);
                UInt32(2U + (point.CourseProgress.HasValue ? 1U : 0U) + (point.SectionId != null ? 1U : 0U) + (point.Y.HasValue ? 1U : 0U));
                if (point.CourseProgress is double progress) { String("courseProgress"); Number(progress); }
                if (point.SectionId != null) { String("sectionId"); String(point.SectionId); }
                String("x"); Number(point.X);
                if (point.Y is double height) { String("y"); Number(height); }
                String("z"); Number(point.Z);
            }

            public void ContactPairs(Dictionary<string, double> pairs)
            {
                Array(pairs.Count);
                if (pairs.Count == 0) return;
                var keys = new string[pairs.Count];
                pairs.Keys.CopyTo(keys, 0);
                System.Array.Sort(keys, StringComparer.Ordinal);
                foreach (string key in keys)
                {
                    Array(2);
                    String(key);
                    Number(pairs[key]);
                }
            }

            public void GhostPairs(HashSet<string> pairs)
            {
                if (pairs == null)
                {
                    Byte(NullTag);
                    return;
                }

                Array(pairs.Count);
                if (pairs.Count == 0) return;
                var keys = new string[pairs.Count];
                pairs.CopyTo(keys);
                System.Array.Sort(keys, StringComparer.Ordinal);
                foreach (string key in keys) String(key);
            }
        }
    }
}
