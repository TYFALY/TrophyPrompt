using System;
using TrophyPrompt.Core;
using TROPHYParser;
using Xunit;

namespace TrophyPrompt.Tests
{
    public class UndoHistoryTests
    {
        private sealed class S
        {
            public S(int v) { V = v; }
            public int V { get; }
        }

        [Fact]
        public void UndoThenRedoReturnsEachState()
        {
            var h = new UndoHistory<S>();
            h.Record(new S(1));
            Assert.True(h.TryUndo(new S(2), out S undone));
            Assert.Equal(1, undone.V);
            Assert.True(h.CanRedo);
            Assert.True(h.TryRedo(undone, out S redone));
            Assert.Equal(2, redone.V);
            Assert.True(h.CanUndo);
            Assert.False(h.CanRedo);
        }

        [Fact]
        public void NewEditClearsRedo()
        {
            var h = new UndoHistory<S>();
            h.Record(new S(1));
            h.TryUndo(new S(2), out _);
            h.Record(new S(1));
            Assert.False(h.CanRedo);
        }

        [Fact]
        public void CapacityDropsOldestSteps()
        {
            var h = new UndoHistory<S>(3);
            for (int i = 0; i < 5; i++)
            {
                h.Record(new S(i));
            }
            Assert.Equal(3, h.UndoCount);
            h.TryUndo(new S(99), out S a);
            h.TryUndo(a, out S b);
            h.TryUndo(b, out S c);
            Assert.Equal(new[] { 4, 3, 2 }, new[] { a.V, b.V, c.V });
            Assert.False(h.TryUndo(c, out _));
        }

        [Fact]
        public void DiscardLastForgetsAFailedEdit()
        {
            var h = new UndoHistory<S>();
            h.Record(new S(1));
            h.DiscardLast();
            Assert.False(h.CanUndo);
            h.DiscardLast(); // empty: no-op
        }

        [Fact]
        public void EmptyHistoryRefuses()
        {
            var h = new UndoHistory<S>();
            Assert.False(h.TryUndo(new S(1), out S r));
            Assert.Null(r);
            Assert.False(h.TryRedo(new S(1), out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UndoHistory<S>(0));
        }
    }

    public class PsTimeTests
    {
        private static TimeZoneInfo Zone(string id, TimeSpan baseOffset, bool dst)
        {
            if (!dst)
            {
                return TimeZoneInfo.CreateCustomTimeZone(id, baseOffset, id, id);
            }
            // EU-style rule: +1h from the last Sunday of March to the last Sunday of October.
            var start = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday);
            var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday);
            var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1), start, end);
            return TimeZoneInfo.CreateCustomTimeZone(id, baseOffset, id, id, id + " summer", new[] { rule });
        }

        [Fact]
        public void HalfHourZoneKeepsTheMinutes()
        {
            var india = Zone("T+0530", new TimeSpan(5, 30, 0), false);
            var utc = new DateTime(2012, 6, 1, 12, 0, 0);
            Assert.Equal(new DateTime(2012, 6, 1, 17, 30, 0), PsTime.ToLocal(utc, india));
            Assert.Equal(utc, PsTime.ToUtc(new DateTime(2012, 6, 1, 17, 30, 0), india));
        }

        [Fact]
        public void DaylightSavingUsesTheSummerOffset()
        {
            var cet = Zone("T+0100", TimeSpan.FromHours(1), true);
            var summerUtc = new DateTime(2012, 7, 1, 12, 0, 0);
            var winterUtc = new DateTime(2012, 1, 1, 12, 0, 0);
            Assert.Equal(new DateTime(2012, 7, 1, 14, 0, 0), PsTime.ToLocal(summerUtc, cet));
            Assert.Equal(new DateTime(2012, 1, 1, 13, 0, 0), PsTime.ToLocal(winterUtc, cet));
            Assert.Equal(summerUtc, PsTime.ToUtc(PsTime.ToLocal(summerUtc, cet), cet));
            Assert.Equal(winterUtc, PsTime.ToUtc(PsTime.ToLocal(winterUtc, cet), cet));
        }

        [Fact]
        public void ZeroStaysZeroAndNegativeZonesDoNotUnderflow()
        {
            var ny = Zone("T-0500", TimeSpan.FromHours(-5), false);
            Assert.Equal(0, PsTime.ToLocal(new DateTime(0), ny).Ticks);
            Assert.Equal(0, PsTime.ToUtc(new DateTime(0), ny).Ticks);
            // One tick past zero used to throw when shifted back five hours.
            Assert.Equal(0, PsTime.ToLocal(new DateTime(1), ny).Ticks);
        }

        [Fact]
        public void SkippedSpringHourDoesNotThrow()
        {
            var cet = Zone("T+0100", TimeSpan.FromHours(1), true);
            // 2012-03-25 02:30 does not exist in this zone.
            DateTime r = PsTime.ToUtc(new DateTime(2012, 3, 25, 2, 30, 0), cet);
            Assert.Equal(new DateTime(2012, 3, 25, 1, 30, 0), r);
        }
    }

    public class SnapshotTests
    {
        // RPCS3 mode builds an empty TROPTRNS without a file on disk.
        private static TROPTRNS Empty() => new TROPTRNS(null, true);

        [Fact]
        public void RestoreUndoesUnlockAndTimeChange()
        {
            var t = Empty();
            var a = new DateTime(2012, 5, 1, 10, 0, 0);
            t.PutTrophy(1, 4, a);
            var snap = t.CreateSnapshot();

            t.ChangeTime(1, a.AddHours(3));
            t.PutTrophy(2, 4, a.AddHours(1));
            Assert.Equal(a.AddHours(3), t[1].Value.Time);

            t.RestoreSnapshot(snap);
            Assert.Equal(a, t[1].Value.Time);
            Assert.False(t[2].HasValue);
        }

        [Fact]
        public void SnapshotIsNotChangedByLaterEditsOrRestores()
        {
            var t = Empty();
            var a = new DateTime(2012, 5, 1, 10, 0, 0);
            t.PutTrophy(1, 4, a);
            var snap = t.CreateSnapshot();
            t.RestoreSnapshot(snap);
            // The time setter writes into the struct's byte array in place;
            // a shared array would change the snapshot too.
            t.ChangeTime(1, a.AddDays(2));
            t.RestoreSnapshot(snap);
            Assert.Equal(a, t[1].Value.Time);
            t.DeleteTrophyByID(1);
            t.RestoreSnapshot(snap);
            Assert.True(t[1].HasValue);
        }

        [Fact]
        public void RestoreRejectsNull()
        {
            Assert.Throws<ArgumentNullException>(() => Empty().RestoreSnapshot(null));
        }
    }
}
