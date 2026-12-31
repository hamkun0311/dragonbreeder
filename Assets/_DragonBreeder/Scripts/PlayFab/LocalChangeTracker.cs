using System;

namespace DragonBreeder.Backend
{
    /// <summary>Tracks revisions until the corresponding snapshot has been acknowledged.</summary>
    public sealed class LocalChangeTracker
    {
        public const double IntervalSeconds = 3.0;
        private long revision;
        private long acknowledged;
        private long inFlightRevision;
        private double nextAttempt;
        private bool inFlight;

        public bool IsDirty => revision != acknowledged;
        public bool InFlight => inFlight;
        public long Revision => revision;

        public void Acknowledge(long savedRevision)
        {
            if (savedRevision < acknowledged || savedRevision > revision) throw new InvalidOperationException("Invalid saved revision.");
            acknowledged = savedRevision;
        }

        public void Changed(double now)
        {
            if (revision == long.MaxValue) throw new InvalidOperationException("Local revision overflow.");
            if (!IsDirty && !inFlight) nextAttempt = now + IntervalSeconds;
            revision++;
        }

        // Time is supplied by the caller so tests and the runtime can use a monotonic clock.
        public bool TryBegin(double now, bool flush, out long snapshotRevision)
        {
            snapshotRevision = 0;
            if (!IsDirty || inFlight || (!flush && now < nextAttempt)) return false;
            inFlight = true;
            inFlightRevision = revision;
            snapshotRevision = revision;
            nextAttempt = now + IntervalSeconds;
            return true;
        }

        public void Complete(long snapshotRevision, bool succeeded, double now)
        {
            if (!inFlight || snapshotRevision != inFlightRevision)
                throw new InvalidOperationException("Completion does not match the in-flight snapshot.");
            inFlight = false;
            if (succeeded) acknowledged = snapshotRevision;
            else nextAttempt = now + IntervalSeconds;
        }
    }
}
